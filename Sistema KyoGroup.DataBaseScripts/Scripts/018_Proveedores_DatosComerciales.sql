/* ============================================================================
   018 — Proveedores: rubro, condiciones de pago e impuestos.
   Une la base unificada (columnas A–G) con las percepciones/retenciones
   de la hoja PARAMETROS de la lista de precios.
   Idempotente. Ejecutar sobre Sistema_KyoGroup.
   ============================================================================ */

SET NOCOUNT ON;
GO

IF COL_LENGTH('Proveedores', 'Rubro') IS NULL
    ALTER TABLE Proveedores ADD Rubro varchar(80) NULL;
IF COL_LENGTH('Proveedores', 'Subrubro') IS NULL
    ALTER TABLE Proveedores ADD Subrubro varchar(80) NULL;
IF COL_LENGTH('Proveedores', 'FormaPago') IS NULL
    ALTER TABLE Proveedores ADD FormaPago varchar(80) NULL;
IF COL_LENGTH('Proveedores', 'PlazoDias') IS NULL
    ALTER TABLE Proveedores ADD PlazoDias int NULL;
IF COL_LENGTH('Proveedores', 'CondicionPago') IS NULL
    ALTER TABLE Proveedores ADD CondicionPago varchar(80) NULL;
IF COL_LENGTH('Proveedores', 'PercepcionIibb') IS NULL
    ALTER TABLE Proveedores ADD PercepcionIibb decimal(6, 2) NULL;
IF COL_LENGTH('Proveedores', 'PercepcionIva') IS NULL
    ALTER TABLE Proveedores ADD PercepcionIva decimal(6, 2) NULL;
IF COL_LENGTH('Proveedores', 'OtrosImpuestos') IS NULL
    ALTER TABLE Proveedores ADD OtrosImpuestos decimal(6, 2) NULL;
IF COL_LENGTH('Proveedores', 'RetencionIibb') IS NULL
    ALTER TABLE Proveedores ADD RetencionIibb decimal(6, 2) NULL;
IF COL_LENGTH('Proveedores', 'RetencionGanancias') IS NULL
    ALTER TABLE Proveedores ADD RetencionGanancias decimal(6, 2) NULL;
IF COL_LENGTH('Proveedores', 'RetencionIva') IS NULL
    ALTER TABLE Proveedores ADD RetencionIva decimal(6, 2) NULL;
GO
