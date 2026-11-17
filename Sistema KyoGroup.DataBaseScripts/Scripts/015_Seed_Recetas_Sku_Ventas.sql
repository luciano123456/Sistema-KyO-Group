/* ============================================================================
   015 — Recetas carta (SKU MaxiRest) para que las ventas matcheen,
          precio de venta y la fórmula real de Crispi White Niguiri (SKU 59).
   Sale de los RankingVentas de Charcas, Cañitas y Arcos, y de Recetas.xlsx.
   Idempotente. Ejecutar después de 013 y 014.
   La cantidad de cada insumo es por porción vendida (la explosión de la
   planilla estaba calculada para 10 porciones de ejemplo).
   ============================================================================ */
SET NOCOUNT ON;
SET XACT_ABORT ON;

DECLARE @Ahora DATETIME = GETDATE();
DECLARE @IdUsuario INT = (SELECT TOP 1 Id FROM Usuarios ORDER BY Id);
IF @IdUsuario IS NULL
    THROW 50001, N'No hay usuarios. Creá uno antes de seedear.', 1;
DECLARE @IdUN INT = (SELECT TOP 1 Id FROM Unidades_Negocio ORDER BY Id);
IF @IdUN IS NULL
    THROW 50002, N'No hay unidad de negocio.', 1;

DECLARE @IdUM INT = (SELECT TOP 1 Id FROM Unidades_Medida WHERE Nombre = N'Un');
IF @IdUM IS NULL
BEGIN
    INSERT INTO Unidades_Medida (Nombre) VALUES (N'Un');
    SET @IdUM = SCOPE_IDENTITY();
END

DECLARE @Rub TABLE (Nombre VARCHAR(150) NOT NULL PRIMARY KEY);
DECLARE @Rec TABLE (
    Sku VARCHAR(150) NOT NULL PRIMARY KEY,
    Descripcion VARCHAR(250) NOT NULL,
    Rubro VARCHAR(150) NOT NULL,
    Precio DECIMAL(18,2) NOT NULL
);

INSERT INTO @Rub (Nombre) VALUES
(N'VARIOS'),
(N'DELIVERY'),
(N'MENU / PROMO'),
(N'NIGUIRIS'),
(N'ROLLS'),
(N'COMBINADOS'),
(N'GEISHAS'),
(N'ENTRADAS'),
(N'SASHIMIS'),
(N'PRINCIPALES'),
(N'APPETIZERS'),
(N'POSTRES'),
(N'BEBIDAS CON ALCOHOL'),
(N'TEMAKIS'),
(N'BEBIDAS SIN ALCOHOL'),
(N'TIRADITOS'),
(N'BLANCOS'),
(N'ESP / APER'),
(N'TINTOS'),
(N'CUBIERTO'),
(N'CAFETERIA'),
(N'CAPSULAS'),
(N'TRAGOS'),
(N'LICORES'),
(N'CELIACOS');
INSERT INTO @Rec (Sku, Descripcion, Rubro, Precio) VALUES
(N'1', N'Servicio de mesa', N'CUBIERTO', 4200.00),
(N'10', N'Langostinos Crocantes 2u.', N'ENTRADAS', 17100.00),
(N'100', N'Salmon Teriyaki', N'PRINCIPALES', 59100.00),
(N'1018', N'Chandon Aperitif', N'ESP / APER', 35000.00),
(N'102', N'Wok de Mero y Camarones', N'PRINCIPALES', 46200.00),
(N'1024', N'Aquarius Pomelo', N'BEBIDAS SIN ALCOHOL', 5800.00),
(N'1025', N'Aquarius Naranja', N'BEBIDAS SIN ALCOHOL', 5400.00),
(N'1026', N'Aquarius Manzana', N'BEBIDAS SIN ALCOHOL', 5800.00),
(N'1027', N'Aquarius Pera', N'BEBIDAS SIN ALCOHOL', 5800.00),
(N'1029', N'Bonaqua con gas', N'BEBIDAS SIN ALCOHOL', 0.00),
(N'103', N'Wok de Vegetales y Arroz', N'PRINCIPALES', 21500.00),
(N'1030', N'Smartwater sin gas', N'BEBIDAS SIN ALCOHOL', 5200.00),
(N'1031', N'Smartwater con gas', N'BEBIDAS SIN ALCOHOL', 5200.00),
(N'1032', N'Trivento Golden Reserve Malbec', N'TINTOS', 37700.00),
(N'1033', N'Trivento Golden Reserve Cabernet Franc', N'TINTOS', 37700.00),
(N'1034', N'El Mirador Mosctael', N'BLANCOS', 17600.00),
(N'1035', N'El Mirador Pedro Ximenez', N'TINTOS', 17600.00),
(N'104', N'Salmon Grille', N'PRINCIPALES', 59100.00),
(N'10405', N'Palitos', N'VARIOS', 0.00),
(N'1048', N'Menu Club Ejecutivo', N'MENU / PROMO', 21000.00),
(N'1049', N'Menu Gala', N'BEBIDAS CON ALCOHOL', 60000.00),
(N'1068', N'Baron B Extra Brut', N'ESP / APER', 61400.00),
(N'1069', N'Chandon Brut Nature', N'ESP / APER', 45900.00),
(N'1070', N'Chandon Rose', N'ESP / APER', 35700.00),
(N'1072', N'Chandon Extra Brut', N'ESP / APER', 35700.00),
(N'1083', N'Chandon Delice', N'ESP / APER', 35000.00),
(N'1084', N'Chandon Extra Brut 187', N'ESP / APER', 11600.00),
(N'1085', N'Chandon Mini Rosé 187', N'ESP / APER', 11600.00),
(N'1097', N'Entrada cena de jazz', N'BEBIDAS CON ALCOHOL', 50000.00),
(N'11', N'Arrollados Primavera 2u.', N'ENTRADAS', 17100.00),
(N'1101', N'Red Mojito', N'TRAGOS', 11900.00),
(N'1103', N'Fresco y Tardio', N'TRAGOS', 9400.00),
(N'1104', N'Caipiroska de Maracuya', N'TRAGOS', 8400.00),
(N'1108', N'Caipiroska de Frutos Rojos', N'TRAGOS', 8400.00),
(N'1110', N'Springba', N'TRAGOS', 5300.00),
(N'1111', N'Limonada de Maracuya', N'TRAGOS', 5300.00),
(N'115', N'Wok de Veg y Arroz con Pollo', N'PRINCIPALES', 32800.00),
(N'116', N'Wok de Veg y Arroz con Lomo', N'PRINCIPALES', 32800.00),
(N'1169', N'Sake Kiku Masamune', N'BEBIDAS CON ALCOHOL', 26300.00),
(N'117', N'Wok de Veg y Arroz Mixto', N'PRINCIPALES', 32800.00),
(N'1172', N'Pisco Sour', N'TRAGOS', 12100.00),
(N'1195', N'3 Tiempos', N'MENU / PROMO', 51200.00),
(N'1198', N'Duo Sushi Experience', N'MENU / PROMO', 86000.00),
(N'1199', N'Combinado Ocean 100p.', N'COMBINADOS', 316800.00),
(N'12', N'Gyosas 2u.', N'ENTRADAS', 0.00),
(N'123', N'Lomo a la Mostaza', N'CELIACOS', 49900.00),
(N'1239', N'Copa de vino tinto menu', N'TINTOS', 0.00),
(N'1240', N'Copa de vino blanco menu', N'BLANCOS', 0.00),
(N'1265', N'Crispy White Niguiri 3un', N'NIGUIRIS', 10200.00),
(N'1267', N'Avocado thai roll 4un', N'ROLLS', 0.00),
(N'1272', N'Combinado Supernova 15p.', N'COMBINADOS', 41000.00),
(N'1277', N'Huancaina Black Roll 4u', N'ROLLS', 13100.00),
(N'1296', N'La Posta White Blend', N'BLANCOS', 35700.00),
(N'1298', N'Casa de herrero Rose', N'TINTOS', 38400.00),
(N'1299', N'Luca Pinot Noir G LOT', N'TINTOS', 85200.00),
(N'13', N'Arrollados Primavera 2u.', N'ENTRADAS', 17100.00),
(N'1304', N'Gin Gordons', N'BEBIDAS CON ALCOHOL', 6100.00),
(N'1307', N'Terrazas de los Andes Rose', N'TINTOS', 37700.00),
(N'1310', N'Johnnie & Lemon', N'TRAGOS', 9400.00),
(N'14', N'Langostinos Crocantes 1u.', N'ENTRADAS', 8700.00),
(N'140', N'Wok Langostinos', N'PRINCIPALES', 32800.00),
(N'1400', N'Luca Chardonnay G LOT', N'BLANCOS', 85200.00),
(N'1401', N'Aruma Malbec - 93 puntos James Suckling', N'TINTOS', 53700.00),
(N'1404', N'Maal Wines Biutiful Malbec', N'TINTOS', 37700.00),
(N'141', N'Wok Pasta Thai Veggie', N'PRINCIPALES', 28400.00),
(N'1450', N'2 Tiempos Fusión: Tiradito acevichado + Roll&Roll 15p', N'MENU / PROMO', 48000.00),
(N'1451', N'3 Tiempos Fusión: Tiradito acevichado + Roll&Roll 15p + Flan de Chocolate Blanco Back', N'MENU / PROMO', 55200.00),
(N'1452', N'2 Tiempos Fusión: Tiradito acevichado + SushiClub 15p', N'MENU / PROMO', 48000.00),
(N'1453', N'3 Tiempos Fusión: Tiradito acevichado + SushiClub 15p + Flan de Chocolate Blanco Back', N'MENU / PROMO', 55200.00),
(N'1454', N'Combinado Roll&Roll 18p.', N'COMBINADOS', 0.00),
(N'1455', N'Combinado Superstar 18p.', N'COMBINADOS', 0.00),
(N'1464', N'Combinado SushiClub Deluxe 12 piezas', N'COMBINADOS', 22900.00),
(N'1465', N'Combinado Blue Sea Deluxe 12 piezas', N'COMBINADOS', 22900.00),
(N'1466', N'Combinado Roll&Roll Deluxe 12 piezas', N'COMBINADOS', 28625.00),
(N'1467', N'Combinado Superstar Deluxe 12 piezas', N'COMBINADOS', 28625.00),
(N'1468', N'Mascota Rose', N'TINTOS', 32300.00),
(N'1469', N'3 Tiempos Fusión: Tiradito acevichado + Roll&Roll 15p + Cheesecake', N'MENU / PROMO', 55200.00),
(N'1470', N'3 Tiempos Fusión: Tiradito acevichado + SushiClub +  Cheesecake', N'MENU / PROMO', 52000.00),
(N'1480', N'Combinado Bio-Veggie Deluxe 12 piezas', N'COMBINADOS', 28625.00),
(N'15', N'Gyosas 2u.', N'ENTRADAS', 17100.00),
(N'152', N'Poke Salmon Thai', N'PRINCIPALES', 21200.00),
(N'153', N'Poke Thai Vegetariana', N'PRINCIPALES', 17400.00),
(N'1542', N'Latitud 33 Chardonnay', N'BLANCOS', 15400.00),
(N'1548', N'Costa y Pampa Chardonnay', N'TINTOS', 56400.00),
(N'155', N'Poke Langostino Furai', N'PRINCIPALES', 21200.00),
(N'1555', N'Salmon crunchy 4un', N'ROLLS', 21600.00),
(N'1556', N'Niguiri de Langostino Fuego Thai 3un', N'NIGUIRIS', 10200.00),
(N'1557', N'Niguiri de Langostino Anticuchero 3un', N'NIGUIRIS', 10200.00),
(N'156', N'Poke Furai Vegetariana', N'PRINCIPALES', 17400.00),
(N'1561', N'Tiradito Acevichado Crocante 7u', N'ENTRADAS', 25300.00),
(N'1562', N'TIRADITO LANGOSTIN & BICAL', N'TIRADITOS', 22000.00),
(N'1602', N'Lujuria de Chocolate', N'POSTRES', 16200.00),
(N'1603', N'Degustación de Chocolate', N'POSTRES', 16200.00),
(N'1604', N'Helado Artesanal Freddo', N'POSTRES', 10300.00),
(N'1606', N'Cheesecake frutos rojos', N'POSTRES', 16000.00),
(N'1611', N'Helado Artesanal', N'POSTRES', 0.00),
(N'1614', N'Bocha de Helado', N'POSTRES', 7200.00),
(N'1615', N'Shots degustación de chocolate', N'POSTRES', 0.00),
(N'1619', N'Cheesecake dulde de leche', N'POSTRES', 16000.00),
(N'1634', N'Combo Pareja', N'COMBINADOS', 75000.00),
(N'1636', N'VEGAN MOUSSE DE CHOCOLATE', N'POSTRES', 7280.00),
(N'1644', N'Trapiche Reserva  chardonnay', N'BLANCOS', 25800.00),
(N'1645', N'Trapiche reserva  malbec', N'TINTOS', 25800.00),
(N'1650', N'El ambiguo La Joven blanco de malbec', N'TINTOS', 26200.00),
(N'1702', N'Cafe en Jarrito', N'CAFETERIA', 0.00),
(N'1704', N'Lagrima', N'CAFETERIA', 0.00),
(N'1714', N'cafe negro', N'CAFETERIA', 0.00),
(N'1715', N'Te Gourmet', N'CAFETERIA', 5100.00),
(N'1716', N'Cafe Americano Cortado', N'CAFETERIA', 0.00),
(N'1718', N'Cafe con Leche', N'CAFETERIA', 3900.00),
(N'1719', N'Cafe', N'CAFETERIA', 5100.00),
(N'1721', N'Cafe Cortado', N'CAFETERIA', 3500.00),
(N'1722', N'Te Palpito Deseo', N'CAFETERIA', 0.00),
(N'1750', N'Ristretto', N'CAFETERIA', 0.00),
(N'1757', N'Lungo Forte', N'CAFETERIA', 0.00),
(N'1763', N'con leche', N'CAFETERIA', 0.00),
(N'1764', N'Corto', N'CAFETERIA', 0.00),
(N'1765', N'jarrito', N'CAFETERIA', 0.00),
(N'1767', N'Lagrima jarrito', N'CAFETERIA', 0.00),
(N'1772', N'Forte', N'CAPSULAS', 0.00),
(N'1773', N'Finesso', N'CAPSULAS', 0.00),
(N'18', N'Langostinos Crujientes 2u.', N'ENTRADAS', 17100.00),
(N'1851', N'Arrollados Primavera 1u.', N'ENTRADAS', 0.00),
(N'1856', N'Combinados 12 piezas', N'MENU / PROMO', 0.00),
(N'1966', N'Combinado Ocean 200p.', N'COMBINADOS', 633400.00),
(N'197', N'Combinado Niguiri Fusion', N'COMBINADOS', 18200.00),
(N'1978', N'Menu Lunch Time', N'MENU / PROMO', 30600.00),
(N'1995', N'Combinado Bio Veggie 30p', N'COMBINADOS', 40950.00),
(N'2', N'Escabeche de Pollo', N'APPETIZERS', 0.00),
(N'20', N'Langostinos Crujientes 2u.', N'ENTRADAS', 17100.00),
(N'2002', N'------------------------------------------', N'VARIOS', 0.00),
(N'20086', N'Barrio: Los Troncos', N'VARIOS', 0.00),
(N'20091', N'Costo de Envio', N'VARIOS', 3300.00),
(N'203', N'Combinado SushiClub 15p.', N'COMBINADOS', 47800.00),
(N'204', N'Combinado SushiClub 30p.', N'COMBINADOS', 93300.00),
(N'205', N'Combinado SushiClub 45p.', N'COMBINADOS', 134900.00),
(N'2055', N'Caipirihna', N'TRAGOS', 9400.00),
(N'2056', N'Caipiroska', N'TRAGOS', 9400.00),
(N'2059', N'Daiquiri', N'TRAGOS', 0.00),
(N'2063', N'Fernet Cola', N'TRAGOS', 12300.00),
(N'2066', N'Gin Tonic', N'TRAGOS', 9400.00),
(N'2071', N'Mojito', N'TRAGOS', 9400.00),
(N'2072', N'Negroni', N'TRAGOS', 11200.00),
(N'2073', N'Old Fashioned', N'TRAGOS', 12300.00),
(N'2092', N'Limonada Clasica', N'TRAGOS', 5300.00),
(N'21', N'Langostinos Crujientes 1u.', N'ENTRADAS', 8700.00),
(N'210', N'Domingo Zen Sushiclub 15 piezas', N'COMBINADOS', 31100.00),
(N'211', N'Combinado Roll & Roll 30p.', N'COMBINADOS', 93300.00),
(N'212', N'Combinado Roll&Roll 30p', N'COMBINADOS', 60645.00),
(N'214', N'Domingo Zen Roll&Roll 15 piezas', N'COMBINADOS', 31100.00),
(N'2140', N'Aperol Spritz', N'TRAGOS', 12500.00),
(N'2141', N'Campari Orange', N'TRAGOS', 9400.00),
(N'2147', N'Ricard', N'TRAGOS', 12500.00),
(N'215', N'Combinado Roll&Roll 30p', N'COMBINADOS', 76400.00),
(N'2201', N'Baileys', N'LICORES', 14600.00),
(N'2311', N'Promo TU DIA', N'MENU / PROMO', 0.00),
(N'2325', N'Gift Box', N'MENU / PROMO', 96000.00),
(N'2327', N'2 Tiempos', N'MENU / PROMO', 34400.00),
(N'2357', N'Invitacion Champgne', N'VARIOS', 0.00),
(N'2361', N'Prueba Comanda Barra de Bebidas', N'VARIOS', 0.00),
(N'2362', N'Prueba Comanda Cocina', N'VARIOS', 0.00),
(N'2363', N'Prueba Comanda Sushi', N'VARIOS', 0.00),
(N'2370', N'Varios', N'VARIOS', 1.00),
(N'2374', N'Gohan', N'ENTRADAS', 5000.00),
(N'2376', N'Latitud 33 Malbec', N'TINTOS', 15400.00),
(N'2460', N'Costo de Envio', N'VARIOS', 2300.00),
(N'248', N'Combinado Roll & Roll 15p.', N'COMBINADOS', 47800.00),
(N'2505', N'2 shots Degustacion', N'POSTRES', 0.00),
(N'2507', N'Promocion especial', N'MENU / PROMO', 0.00),
(N'2522', N'Sopa de calabaza', N'APPETIZERS', 0.00),
(N'2523', N'Sopa Misoshiru', N'ENTRADAS', 5400.00),
(N'263', N'Combinado Roll & Roll 45p.', N'COMBINADOS', 134900.00),
(N'27', N'Mariscos al Fuego', N'ENTRADAS', 21200.00),
(N'270', N'Combinado Blue Sea 15p.', N'COMBINADOS', 47800.00),
(N'271', N'Combinado Blue Sea 30p.', N'COMBINADOS', 93300.00),
(N'272', N'Combinado Blue Sea 45p.', N'COMBINADOS', 134900.00),
(N'273', N'Combinado Intense 15p.', N'COMBINADOS', 47800.00),
(N'274', N'Combinado Intense 30p.', N'COMBINADOS', 93300.00),
(N'275', N'Combinado Intense 45p.', N'COMBINADOS', 134900.00),
(N'277', N'combinado bio veggie 15 p', N'COMBINADOS', 32200.00),
(N'278', N'BIO - Veggie 30p.', N'COMBINADOS', 63000.00),
(N'279', N'BIO - Veggie 45p.', N'COMBINADOS', 90800.00),
(N'280', N'Combinado Sushiclub 30p', N'APPETIZERS', 76400.00),
(N'281', N'Combinado Sushiclub 30p', N'APPETIZERS', 60645.00),
(N'283', N'Combinado Blue Sea 30p', N'COMBINADOS', 76400.00),
(N'286', N'Combinado Superstar 15p.', N'COMBINADOS', 43400.00),
(N'287', N'Combinado Superstar 30p.', N'COMBINADOS', 85000.00),
(N'288', N'Combinado Superstar 45p.', N'COMBINADOS', 122400.00),
(N'289', N'Domingo Zen Superstar 15p', N'COMBINADOS', 31100.00),
(N'29', N'Gyosas Veggie', N'ENTRADAS', 16200.00),
(N'290', N'Combinado Superstar 30p', N'COMBINADOS', 55250.00),
(N'3', N'Pate de Salmón', N'APPETIZERS', 0.00),
(N'3000', N'Combinado Sushiman Selection 40 piezas', N'BEBIDAS CON ALCOHOL', 87500.00),
(N'3001', N'Principales para 2: Wok de Mero y Camarones', N'BEBIDAS CON ALCOHOL', 92300.00),
(N'3003', N'Principales para 2: Chaufa Pollo Back', N'BEBIDAS CON ALCOHOL', 65600.00),
(N'3005', N'Roll&Roll 15p + Corona', N'BEBIDAS CON ALCOHOL', 36000.00),
(N'3006', N'Roll&Roll 15p + Stella', N'BEBIDAS CON ALCOHOL', 34000.00),
(N'3007', N'SushiClub 15p + Corona', N'BEBIDAS CON ALCOHOL', 36000.00),
(N'3008', N'SushiClub 15p + Stella', N'BEBIDAS CON ALCOHOL', 34000.00),
(N'3010', N'Menu Gala Jazz', N'BEBIDAS CON ALCOHOL', 50000.00),
(N'3023', N'Vino fuera de carta', N'BEBIDAS CON ALCOHOL', 35000.00),
(N'309', N'Geishas de Salmon x 6', N'GEISHAS', 16500.00),
(N'32', N'Langostinos Crocantes 2u.', N'ENTRADAS', 17100.00),
(N'332', N'Niguiri Anticuchero 3un', N'NIGUIRIS', 10200.00),
(N'344', N'Celerity roll 4un', N'ROLLS', 13000.00),
(N'345', N'Camembert roll 4un', N'ROLLS', 8300.00),
(N'346', N'Merken roll 4un', N'ROLLS', 14000.00),
(N'347', N'Tiger roll 4un', N'ROLLS', 14000.00),
(N'348', N'Buenos aires roll 4un', N'ROLLS', 12900.00),
(N'349', N'Placer roll 4un', N'ROLLS', 13000.00),
(N'35', N'Arrolladitos Vegan', N'ENTRADAS', 16200.00),
(N'350', N'Soul roll 4un', N'ROLLS', 13000.00),
(N'351', N'Feel roll 4un', N'ROLLS', 13000.00),
(N'352', N'Futurama 2 roll 4un', N'ROLLS', 13900.00),
(N'353', N'Honey roll 4un', N'ROLLS', 12000.00),
(N'354', N'Sweet roll 4un', N'ROLLS', 14000.00),
(N'356', N'Philadelphia 4un', N'ROLLS', 12200.00),
(N'357', N'SPF roll 4un', N'ROLLS', 12200.00),
(N'358', N'Citrus roll 4un', N'ROLLS', 13000.00),
(N'359', N'New York roll 4un', N'ROLLS', 14000.00),
(N'360', N'Tex mex 4un', N'ROLLS', 12000.00),
(N'368', N'Flambee x 4', N'ROLLS', 0.00),
(N'370', N'Domingo Zen Blue Sea 15 piezas', N'COMBINADOS', 31100.00),
(N'373', N'Fresh fusion 4un', N'ROLLS', 8300.00),
(N'374', N'Crispy Green roll 4un', N'ROLLS', 8300.00),
(N'375', N'Vegan Boom! x3', N'ROLLS', 0.00),
(N'376', N'Niguiri Palta Thai 3un', N'NIGUIRIS', 9100.00),
(N'377', N'Combinado Blue Sea 30p', N'COMBINADOS', 60645.00),
(N'379', N'Combinado Intense 30p', N'COMBINADOS', 57330.00),
(N'410', N'SC Evolution 4un', N'ROLLS', 13000.00),
(N'418', N'Pink Floyd backroll 3un', N'ROLLS', 18700.00),
(N'436', N'Niguiri fuego thai 3un', N'NIGUIRIS', 10200.00),
(N'438', N'Lunch&Chill', N'MENU / PROMO', 28500.00),
(N'450', N'Sweet treee roll 4un', N'ROLLS', 8300.00),
(N'451', N'Potato Roll x 4', N'ROLLS', 0.00),
(N'453', N'Vegetables & Broccoli  Roll x 4', N'ROLLS', 0.00),
(N'459', N'2x1 Selection I', N'COMBINADOS', 14000.00),
(N'460', N'2x1 Selection II', N'COMBINADOS', 14000.00),
(N'470', N'Langostino thai roll 4un', N'ROLLS', 14200.00),
(N'482', N'Pink Floyd BackRoll 1u', N'ROLLS', 7000.00),
(N'483', N'Milano Backroll 4un', N'ROLLS', 14000.00),
(N'484', N'Three backroll 4unn', N'ROLLS', 14000.00),
(N'485', N'Crazy backroll 4un', N'ROLLS', 14000.00),
(N'487', N'Ensalada Tataki Back', N'ENTRADAS', 30900.00),
(N'488', N'Ceviche Back', N'ENTRADAS', 25800.00),
(N'489', N'Lomo Anticuchero Back', N'PRINCIPALES', 56700.00),
(N'490', N'Chaufa Pollo Back', N'PRINCIPALES', 32800.00),
(N'491', N'Lomo saltado huancaina back', N'PRINCIPALES', 46200.00),
(N'492', N'Sorrentinos Back', N'PRINCIPALES', 32500.00),
(N'493', N'Flan Chocolate Blanco Back', N'POSTRES', 16000.00),
(N'494', N'Suspiro Cake Back', N'POSTRES', 16000.00),
(N'495', N'Lomo Criolla Back', N'PRINCIPALES', 34020.00),
(N'496', N'Ceviche Back (media porcion)', N'ENTRADAS', 14500.00),
(N'5', N'Cubierto', N'VARIOS', 0.00),
(N'51', N'Ceviche Roll', N'ROLLS', 0.00),
(N'512', N'Chick & Chips', N'PRINCIPALES', 17100.00),
(N'513', N'Peque de Pollo', N'PRINCIPALES', 17100.00),
(N'514', N'Peque de Lomo', N'PRINCIPALES', 17100.00),
(N'518', N'Spicy citrix 4un', N'ROLLS', 12000.00),
(N'52', N'Boom sugerido', N'ROLLS', 18700.00),
(N'55', N'Boom 6un', N'ROLLS', 18700.00),
(N'5585', N'Lorca Fantasia sauvignon blanc', N'BLANCOS', 20100.00),
(N'59', N'Ceviche roll 4un', N'ROLLS', 14000.00),
(N'600', N'Sashimi de Salmon 5un', N'SASHIMIS', 17600.00),
(N'6000', N'Salsa Buenos Aires 50 Grs', N'DELIVERY', 2500.00),
(N'6001', N'Salsa Futurama 50 Grs', N'DELIVERY', 2500.00),
(N'6002', N'Salsa Teriyaki 50 Grs', N'DELIVERY', 2500.00),
(N'6004', N'Wasabi 6 Grs', N'DELIVERY', 1400.00),
(N'6005', N'Jengibre Avinagrado 8 Grs', N'DELIVERY', 1400.00),
(N'6006', N'Salsa de Soja', N'DELIVERY', 2100.00),
(N'6007', N'Salsa de Soja Light', N'DELIVERY', 2100.00),
(N'6009', N'Palitos Armados', N'DELIVERY', 0.00),
(N'6010', N'WEB comensal', N'DELIVERY', 0.00),
(N'6021', N'Abona Efectivo', N'DELIVERY', 0.00),
(N'6026', N'Salsa Agridulce 50 Grs', N'DELIVERY', 2500.00),
(N'6033', N'Coca Cola 500ml', N'BEBIDAS SIN ALCOHOL', 5800.00),
(N'6034', N'Coca Cola Light 500ml', N'BEBIDAS SIN ALCOHOL', 4160.00),
(N'6035', N'Coca Cola Zero 500ml', N'BEBIDAS SIN ALCOHOL', 5800.00),
(N'6038', N'Sprite 500ml', N'BEBIDAS SIN ALCOHOL', 5800.00),
(N'6039', N'Sprite Zero 500ml', N'BEBIDAS SIN ALCOHOL', 5800.00),
(N'6045', N'Agua con Gas 500ml', N'BEBIDAS SIN ALCOHOL', 5200.00),
(N'6046', N'Agua sin Gas 500ml', N'BEBIDAS SIN ALCOHOL', 5200.00),
(N'6049', N'Cerveza Corona', N'BEBIDAS CON ALCOHOL', 10200.00),
(N'6050', N'Comensales', N'DELIVERY', 0.00),
(N'6053', N'Cheesecake delivery', N'POSTRES', 14400.00),
(N'6056', N'Salsa Agripicante 50 Grs', N'DELIVERY', 2500.00),
(N'6057', N'Salsa Honey 50 Grs', N'DELIVERY', 2500.00),
(N'6058', N'Salsa Mango 50 Grs', N'DELIVERY', 2500.00),
(N'6059', N'Salsa de Soja Apta Celiacos', N'DELIVERY', 2100.00),
(N'6093', N'Lo Espera', N'VARIOS', 0.00),
(N'6097', N'Salsa Maracuya 50 Grs', N'DELIVERY', 2500.00),
(N'61', N'Bondiola Braseada', N'PRINCIPALES', 32200.00),
(N'6105', N'Stella Artois Sin alcohol lata', N'BEBIDAS SIN ALCOHOL', 5400.00),
(N'6107', N'Cheesecake', N'POSTRES', 16000.00),
(N'6112', N'Descuento del 25% por ser socio de SPORTCLUB (Si elegiste promociones especiales, se ha aplicado automáticamente el mayor beneficio disponible)', N'VARIOS', 0.00),
(N'612', N'Combinado Sushiman Selection 8p.', N'COMBINADOS', 30875.00),
(N'613', N'Sushiman Selection 18 piezas', N'COMBINADOS', 46375.00),
(N'6132', N'Corona sin alcohol porron', N'BEBIDAS CON ALCOHOL', 0.00),
(N'614', N'Combinado Sushiman Selection 32p.', N'COMBINADOS', 72250.00),
(N'617', N'Agua Benedictino sin gas', N'BEBIDAS SIN ALCOHOL', 0.00),
(N'618', N'Agua Benedictino con gas', N'BEBIDAS SIN ALCOHOL', 0.00),
(N'620', N'Combinado Backroll 15 piezas', N'COMBINADOS', 47800.00),
(N'621', N'Combinado Backroll 30 piezas', N'COMBINADOS', 93300.00),
(N'622', N'Combinado Backroll 45 piezas', N'COMBINADOS', 134900.00),
(N'6400', N'Fond de Cave Reserva Malbec', N'TINTOS', 23100.00),
(N'6416', N'Terrazas de los Andes R Mal', N'TINTOS', 35700.00),
(N'6431', N'Terrazas de los Andes Reserva Chardonnay', N'BLANCOS', 37700.00),
(N'6456', N'Altos del Plata Chardonnay', N'BLANCOS', 21600.00),
(N'65', N'Sopa Misoshiru Appetizer', N'APPETIZERS', 0.00),
(N'6522', N'Lujuria de Chocolate', N'POSTRES', 16200.00),
(N'6523', N'3 Tiempos Plant Based', N'MENU / PROMO', 39000.00),
(N'6557', N'Latitud 33 Sauvignon Blanc', N'BLANCOS', 15400.00),
(N'6580', N'Chandon Brut Nature Rose', N'ESP / APER', 45900.00),
(N'6610', N'Uxmal Moscatel de Alejandria', N'BLANCOS', 26700.00),
(N'700', N'Niguiri de Salmon x 6', N'NIGUIRIS', 17600.00),
(N'7048', N'AQA sin gas', N'BEBIDAS SIN ALCOHOL', 4900.00),
(N'7049', N'AQA con gas', N'BEBIDAS SIN ALCOHOL', 4900.00),
(N'706', N'Niguiri de Salmon 3un', N'NIGUIRIS', 10200.00),
(N'707', N'Geishas de salmon 3un', N'GEISHAS', 9000.00),
(N'716', N'Combinado Selection 100p.', N'COMBINADOS', 285800.00),
(N'717', N'Combinado Selection 200p.', N'COMBINADOS', 571400.00),
(N'726', N'Te en saquito DULCE MANZANILLA', N'CAFETERIA', 0.00),
(N'727', N'Te en saquito SILENCIO ANDINO', N'CAFETERIA', 0.00),
(N'728', N'Te en saquito INTI YOGA', N'CAFETERIA', 5100.00),
(N'729', N'Te en saquito PATAGONICO ROOIBO', N'CAFETERIA', 0.00),
(N'730', N'Te en saquito INTI MATCHA', N'CAFETERIA', 4700.00),
(N'731', N'Te en saquito CHAMAN CHAI', N'CAFETERIA', 0.00),
(N'732', N'Te en saquito ILUMINE', N'CAFETERIA', 0.00),
(N'74', N'Bondiola Teriyaki', N'PRINCIPALES', 30400.00),
(N'740', N'Geishas de Salmon Ahumado 3u', N'GEISHAS', 9500.00),
(N'75', N'Yaquitori colchon mix', N'PRINCIPALES', 30400.00),
(N'76', N'Brochette anticuchera pollo', N'PRINCIPALES', 32800.00),
(N'79', N'Wok pasta thai pollo', N'PRINCIPALES', 30400.00),
(N'8', N'Hummus Arveja', N'APPETIZERS', 0.00),
(N'80', N'Wok pasta thai langostinos', N'PRINCIPALES', 43500.00),
(N'800', N'Temaki de Salmon x 1', N'TEMAKIS', 13200.00),
(N'8000', N'SushiBeer', N'MENU / PROMO', 34500.00),
(N'8001', N'SushiBeer', N'MENU / PROMO', 37375.00),
(N'802', N'Temaki de Langostino x 1', N'TEMAKIS', 13200.00),
(N'856', N'Copa vino tinto Biutiful Malbec', N'BEBIDAS CON ALCOHOL', 0.00),
(N'9', N'Hummus Remolacha', N'APPETIZERS', 0.00),
(N'900', N'Agua Villavicencio con gas', N'BEBIDAS SIN ALCOHOL', 0.00),
(N'9000', N'SIN picante', N'VARIOS', 0.00),
(N'9001', N'CON picante', N'VARIOS', 0.00),
(N'9002', N'SIN reduccion de frutos rojos', N'VARIOS', 0.00),
(N'9003', N'CON reduccion de frutos rojos', N'VARIOS', 0.00),
(N'901', N'Agua Villavicencio sin gas', N'BEBIDAS SIN ALCOHOL', 0.00),
(N'903', N'Jugo de Naranja Exprimido', N'BEBIDAS SIN ALCOHOL', 5800.00),
(N'914', N'Coca Cola 350ml', N'BEBIDAS SIN ALCOHOL', 5800.00),
(N'915', N'Coca Cola Light 350ml', N'BEBIDAS SIN ALCOHOL', 5800.00),
(N'916', N'Coca Cola Zero 350ml', N'BEBIDAS SIN ALCOHOL', 5800.00),
(N'917', N'Sprite 350ml', N'BEBIDAS SIN ALCOHOL', 5800.00),
(N'918', N'Sprite Zero 350ml', N'BEBIDAS SIN ALCOHOL', 5800.00),
(N'919', N'Fanta Naranja 350ml', N'BEBIDAS SIN ALCOHOL', 5800.00),
(N'924', N'Schweppes Tonica', N'BEBIDAS SIN ALCOHOL', 5800.00),
(N'929', N'Stella Artois', N'BEBIDAS CON ALCOHOL', 7300.00),
(N'953', N'Porron Cerveza', N'BEBIDAS CON ALCOHOL', 7600.00),
(N'954', N'Andes Origen Rubia Lata', N'BEBIDAS CON ALCOHOL', 0.00),
(N'956', N'Andes Origen Negra Lata', N'BEBIDAS CON ALCOHOL', 7300.00),
(N'957', N'Patagonia 24.7 IPA Lata', N'BEBIDAS CON ALCOHOL', 9100.00),
(N'981', N'Copa de vino tinto', N'BEBIDAS CON ALCOHOL', 11100.00),
(N'982', N'Copa de vino blanco', N'BEBIDAS CON ALCOHOL', 11100.00),
(N'992', N'Combinado Neo 15p.', N'COMBINADOS', 43400.00),
(N'993', N'Combinado Neo 30p.', N'COMBINADOS', 85000.00),
(N'994', N'Combinado Neo 45p.', N'COMBINADOS', 122400.00),
(N'995', N'Domingo Zen Neo 15p', N'COMBINADOS', 31100.00),
(N'996', N'Combinado Neo 30p', N'COMBINADOS', 55250.00);

INSERT INTO Recetas_Categorias (Nombre)
SELECT r.Nombre FROM @Rub r
WHERE NOT EXISTS (SELECT 1 FROM Recetas_Categorias x WHERE x.Nombre = r.Nombre);

INSERT INTO Recetas
    (IdUnidadNegocio, Sku, Descripcion, IdUnidadMedida, IdCategoria,
     CostoSubRecetas, CostoInsumos, CostoPorcion, Rendimiento, CostoUnitario,
     FechaActualizacion, IdUsuarioRegistra, FechaRegistra)
SELECT @IdUN, r.Sku, r.Descripcion, @IdUM, cat.Id,
       0, 0, 0, 1, 0,
       @Ahora, @IdUsuario, @Ahora
FROM @Rec r
INNER JOIN Recetas_Categorias cat ON cat.Nombre = r.Rubro
WHERE NOT EXISTS (SELECT 1 FROM Recetas x WHERE x.Sku = r.Sku);

INSERT INTO Recetas_UnidadesNegocio (IdReceta, IdUnidadNegocio)
SELECT rec.Id, @IdUN
FROM Recetas rec
INNER JOIN @Rec r ON r.Sku = rec.Sku
WHERE NOT EXISTS (
    SELECT 1 FROM Recetas_UnidadesNegocio u WHERE u.IdReceta = rec.Id AND u.IdUnidadNegocio = @IdUN
);

MERGE Recetas_PreciosVenta AS p
USING (
    SELECT rec.Id AS IdReceta, r.Precio
    FROM @Rec r
    INNER JOIN Recetas rec ON rec.Sku = r.Sku
    WHERE r.Precio > 0
) AS s ON p.IdReceta = s.IdReceta
WHEN MATCHED AND p.Precio <> s.Precio THEN UPDATE SET Precio = s.Precio, FechaActualizacion = @Ahora
WHEN NOT MATCHED THEN INSERT (IdReceta, Precio, FechaActualizacion) VALUES (s.IdReceta, s.Precio, @Ahora);


/* Fórmula SKU 59 — Crispi White Niguiri, explosión por porción vendida. */
IF NOT EXISTS (SELECT 1 FROM Recetas_Categorias WHERE Nombre = N'NIGUIRIS')
    INSERT INTO Recetas_Categorias (Nombre) VALUES (N'NIGUIRIS');

IF NOT EXISTS (SELECT 1 FROM Recetas WHERE Sku = N'59')
BEGIN
    INSERT INTO Recetas
        (IdUnidadNegocio, Sku, Descripcion, IdUnidadMedida, IdCategoria,
         CostoSubRecetas, CostoInsumos, CostoPorcion, Rendimiento, CostoUnitario,
         FechaActualizacion, IdUsuarioRegistra, FechaRegistra)
    SELECT @IdUN, N'59', N'Crispi White Niguiri', @IdUM, c.Id, 0, 0, 0, 1, 0, @Ahora, @IdUsuario, @Ahora
    FROM Recetas_Categorias c WHERE c.Nombre = N'NIGUIRIS';
END

DECLARE @IdRec59 INT = (SELECT TOP 1 Id FROM Recetas WHERE Sku = N'59' ORDER BY Id);

DECLARE @F TABLE (Descripcion VARCHAR(150) NOT NULL, Um VARCHAR(50) NOT NULL, Cantidad DECIMAL(20,6) NOT NULL);

INSERT INTO @F (Descripcion, Um, Cantidad) VALUES
(N'Aceite de girasol', N'Kg', 0.0041958),
(N'Ajinomoto', N'Kg', 0.0000636),
(N'Alga Nori', N'Un', 0.0200000),
(N'Arroz crudo', N'Kg', 0.0228075),
(N'Azucar', N'Kg', 0.0060201),
(N'Cebolla morada', N'Kg', 0.0041958),
(N'Cilantro', N'Kg', 0.0031259),
(N'Crema de Leche al 39%', N'Kg', 0.0011278),
(N'Jugo de Lima', N'Kg', 0.0102587),
(N'Jugo de Limon', N'Kg', 0.0006767),
(N'Maiz Cancha', N'Kg', 0.0015000),
(N'Palta Hass', N'Kg', 0.0054135),
(N'Pescado Blanco', N'Kg', 0.0240000),
(N'Rocoto fresco', N'Kg', 0.0016783),
(N'Sal Fina', N'Kg', 0.0002781),
(N'Salsa de Soja', N'Kg', 0.0005874),
(N'Siracha', N'Kg', 0.0002098),
(N'Tabasco', N'Kg', 0.0000677),
(N'Vinagre de Alcohol', N'Kg', 0.0100334);

INSERT INTO Unidades_Medida (Nombre)
SELECT DISTINCT f.Um FROM @F f
WHERE NOT EXISTS (SELECT 1 FROM Unidades_Medida u WHERE u.Nombre = f.Um);

DECLARE @CatGen INT = (SELECT TOP 1 Id FROM Insumos_Categorias WHERE Nombre = N'General');
IF @CatGen IS NULL
BEGIN
    INSERT INTO Insumos_Categorias (Nombre) VALUES (N'General');
    SET @CatGen = SCOPE_IDENTITY();
END

INSERT INTO Insumos (Sku, Descripcion, IdUnidadMedida, IdCategoria, FechaActualizacion, IdUsuarioRegistra, FechaRegistra)
SELECT N'SC-R59-' + RIGHT(N'00' + CAST(ROW_NUMBER() OVER (ORDER BY f.Descripcion) AS VARCHAR(10)), 3),
       f.Descripcion, um.Id, @CatGen, @Ahora, @IdUsuario, @Ahora
FROM @F f
INNER JOIN Unidades_Medida um ON um.Nombre = f.Um
WHERE NOT EXISTS (SELECT 1 FROM Insumos x WHERE x.Descripcion = f.Descripcion);

IF NOT EXISTS (SELECT 1 FROM Recetas_Insumos WHERE IdReceta = @IdRec59)
BEGIN
    INSERT INTO Recetas_Insumos (IdReceta, IdInsumo, Cantidad, CostoUnitario, SubTotal, IdUsuarioRegistra, FechaRegistra)
    SELECT @IdRec59, ins.Id, f.Cantidad,
           ISNULL((
                SELECT MIN(l.CostoUnitario)
                FROM Insumos_Proveedores ip
                INNER JOIN Proveedores_Insumos_Listas l ON l.Id = ip.IdListaProveedor
                WHERE ip.IdInsumo = ins.Id AND l.CostoUnitario > 0
           ), 0),
           ROUND(f.Cantidad * ISNULL((
                SELECT MIN(l.CostoUnitario)
                FROM Insumos_Proveedores ip
                INNER JOIN Proveedores_Insumos_Listas l ON l.Id = ip.IdListaProveedor
                WHERE ip.IdInsumo = ins.Id AND l.CostoUnitario > 0
           ), 0), 2),
           @IdUsuario, @Ahora
    FROM @F f
    INNER JOIN Insumos ins ON ins.Descripcion = f.Descripcion;

    DECLARE @Costo DECIMAL(20,2) = (SELECT ISNULL(SUM(SubTotal), 0) FROM Recetas_Insumos WHERE IdReceta = @IdRec59);
    UPDATE Recetas
    SET CostoInsumos = @Costo, CostoPorcion = @Costo, CostoUnitario = @Costo, Rendimiento = 1, FechaActualizacion = @Ahora
    WHERE Id = @IdRec59;
END

PRINT N'Recetas carta y fórmula SKU 59 listas.';

