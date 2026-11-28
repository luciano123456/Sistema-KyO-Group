/* ============================================================================
   012 — Tesorería: anular pagos a proveedor de prueba y asientos huérfanos

   Ejecutar en SSMS contra la base Sistema_KyoGroup.
   Poné @Aplicar = 0 para sólo listar. Con @Aplicar = 1 anula (idempotente:
   sólo toca filas aún no anuladas). Revisá los SELECT antes de aplicar.

   NO crea ni altera tablas (sin DDL). El dominio de caja no borra asientos:
   se marcan Anulado = 1 para que el saldo deje de contarlos.

   Qué hace, en orden (aplicar):
     1. Previsualiza el ejemplo ($3 Pago coca cola / Cocacola) y los huérfanos.
     2. Desvincula ChequesEmitidos.IdPago de esos pagos.
     3. Quita el Haber en Proveedores_CuentaCorriente (TipoMov = PAGO).
     4. Marca Anulado el ProveedoresPagos ligado (por IdCaja o IdMov).
     5. Anula esos asientos de Cajas (PAGO_PROVEEDOR); no se borran.
     6. Limpieza conservadora: asientos PAGO_PROVEEDOR cuyo pago no existe
        o ya estaba anulado (el asiento quedó colgado).

   NO anula pagos a proveedor vigentes que no coincidan con el ejemplo ni
   sean huérfanos. Para borrar a mano por Id, usá el bloque comentado al final.

   Completar 009_Tesoreria_Cajas_Gastos.sql si Cajas.Anulado no existe.
   ============================================================================ */

-- USE Sistema_KyoGroup;
SET NOCOUNT ON;
SET XACT_ABORT ON;
GO

DECLARE @Aplicar BIT = 0; -- 0 = sólo previsualizar; 1 = anular (revisá los SELECT y volvé a ejecutar)
DECLARE @Motivo VARCHAR(200) = N'Limpieza 012: pago a proveedor / asiento automático huérfano';
DECLARE @EgresoEjemplo DECIMAL(18, 2) = 3.00;
DECLARE @CntCajas INT = 0;
DECLARE @CntPagos INT = 0;
DECLARE @HayPagos BIT = 0;
DECLARE @HayCC BIT = 0;
DECLARE @HayCheques BIT = 0;
DECLARE @Err NVARCHAR(4000);

IF OBJECT_ID(N'dbo.ProveedoresPagos', N'U') IS NOT NULL SET @HayPagos = 1;
IF OBJECT_ID(N'dbo.Proveedores_CuentaCorriente', N'U') IS NOT NULL SET @HayCC = 1;
IF OBJECT_ID(N'dbo.ChequesEmitidos', N'U') IS NOT NULL
   AND COL_LENGTH(N'dbo.ChequesEmitidos', N'IdPago') IS NOT NULL
    SET @HayCheques = 1;

IF OBJECT_ID(N'dbo.Cajas', N'U') IS NULL
BEGIN
    RAISERROR(N'No existe dbo.Cajas. Aplicá 009_Tesoreria_Cajas_Gastos.sql primero.', 16, 1);
    RETURN;
END;

/* ── 0. Previsualización (siempre se imprime) ─────────────────────────────── */

PRINT N'--- Ejemplo: PAGO_PROVEEDOR ~ $3 (Coca cola / Cocacola) ---';
SELECT c.Id, c.Fecha, c.IdCuenta, c.TipoMov, c.IdMov, c.Concepto, c.Egreso, c.Anulado, IdCaja = c.Id
FROM dbo.Cajas c
WHERE c.TipoMov = N'PAGO_PROVEEDOR'
  AND ISNULL(c.Anulado, 0) = 0
  AND c.Egreso = @EgresoEjemplo
  AND (
        c.Concepto LIKE N'%coca cola%'
     OR c.Concepto LIKE N'%cocacola%'
     OR c.Concepto LIKE N'%Cocacola%'
  );

IF OBJECT_ID(N'dbo.ProveedoresPagos', N'U') IS NOT NULL
BEGIN
    PRINT N'--- Pagos ligados al ejemplo (por IdCaja o concepto/importe) ---';
    SELECT p.Id, p.IdProveedor, p.Fecha, p.Concepto, p.Importe, p.Anulado, p.IdCaja, p.IdCuentaCorriente
    FROM dbo.ProveedoresPagos p
    WHERE ISNULL(p.Anulado, 0) = 0
      AND (
            p.Importe = @EgresoEjemplo
            AND (p.Concepto LIKE N'%coca cola%' OR p.Concepto LIKE N'%cocacola%' OR p.Concepto LIKE N'%Cocacola%')
         OR EXISTS (
                SELECT 1 FROM dbo.Cajas c
                WHERE c.Id = p.IdCaja
                  AND c.TipoMov = N'PAGO_PROVEEDOR'
                  AND ISNULL(c.Anulado, 0) = 0
                  AND c.Egreso = @EgresoEjemplo
                  AND (c.Concepto LIKE N'%coca cola%' OR c.Concepto LIKE N'%cocacola%' OR c.Concepto LIKE N'%Cocacola%')
            )
      );
END;

PRINT N'--- Huérfanos: asiento PAGO_PROVEEDOR vigente sin pago vivo ---';
SELECT c.Id, c.Fecha, c.Concepto, c.Egreso, c.IdMov, c.Anulado
FROM dbo.Cajas c
WHERE c.TipoMov = N'PAGO_PROVEEDOR'
  AND ISNULL(c.Anulado, 0) = 0
  AND (
        c.IdMov IS NULL
     OR @HayPagos = 0
     OR NOT EXISTS (
            SELECT 1 FROM dbo.ProveedoresPagos p
            WHERE p.Id = c.IdMov AND ISNULL(p.Anulado, 0) = 0
        )
     OR EXISTS (
            SELECT 1 FROM dbo.ProveedoresPagos p
            WHERE p.IdCaja = c.Id AND ISNULL(p.Anulado, 0) = 1
        )
  );

BEGIN TRY
IF @Aplicar = 0
BEGIN
    PRINT N'@Aplicar = 0: sólo previsualización. Poné @Aplicar = 1 y ejecutá de nuevo para anular.';
END
ELSE
BEGIN
BEGIN TRAN;

/* ── 1. Tablas temporales: asientos y pagos a anular (sin DDL de esquema) ── */

IF OBJECT_ID(N'tempdb..#CajasAnular') IS NOT NULL DROP TABLE #CajasAnular;
CREATE TABLE #CajasAnular (Id INT NOT NULL PRIMARY KEY, IdMov INT NULL);

IF OBJECT_ID(N'tempdb..#PagosAnular') IS NOT NULL DROP TABLE #PagosAnular;
CREATE TABLE #PagosAnular (Id INT NOT NULL PRIMARY KEY, IdCaja INT NULL, IdCuentaCorriente INT NULL);

INSERT INTO #CajasAnular (Id, IdMov)
SELECT c.Id, c.IdMov
FROM dbo.Cajas c
WHERE c.TipoMov = N'PAGO_PROVEEDOR'
  AND ISNULL(c.Anulado, 0) = 0
  AND c.Egreso = @EgresoEjemplo
  AND (
        c.Concepto LIKE N'%coca cola%'
     OR c.Concepto LIKE N'%cocacola%'
     OR c.Concepto LIKE N'%Cocacola%'
  );

INSERT INTO #CajasAnular (Id, IdMov)
SELECT c.Id, c.IdMov
FROM dbo.Cajas c
WHERE c.TipoMov = N'PAGO_PROVEEDOR'
  AND ISNULL(c.Anulado, 0) = 0
  AND NOT EXISTS (SELECT 1 FROM #CajasAnular x WHERE x.Id = c.Id)
  AND (
        c.IdMov IS NULL
     OR @HayPagos = 0
     OR NOT EXISTS (
            SELECT 1 FROM dbo.ProveedoresPagos p
            WHERE p.Id = c.IdMov AND ISNULL(p.Anulado, 0) = 0
        )
  );

IF @HayPagos = 1
BEGIN
    INSERT INTO #PagosAnular (Id, IdCaja, IdCuentaCorriente)
    SELECT p.Id, p.IdCaja, p.IdCuentaCorriente
    FROM dbo.ProveedoresPagos p
    WHERE ISNULL(p.Anulado, 0) = 0
      AND (
            EXISTS (SELECT 1 FROM #CajasAnular t WHERE t.IdMov = p.Id)
         OR EXISTS (SELECT 1 FROM #CajasAnular t WHERE t.Id = p.IdCaja)
         OR (
                p.Importe = @EgresoEjemplo
            AND (p.Concepto LIKE N'%coca cola%' OR p.Concepto LIKE N'%cocacola%' OR p.Concepto LIKE N'%Cocacola%')
            )
      );
END;

SELECT @CntCajas = COUNT(*) FROM #CajasAnular;
SELECT @CntPagos = COUNT(*) FROM #PagosAnular;
PRINT N'Asientos de caja a anular: ' + CONVERT(VARCHAR(12), @CntCajas);
PRINT N'Pagos a proveedor a anular: ' + CONVERT(VARCHAR(12), @CntPagos);

/* ── 2. Cheques: desvincular IdPago antes de tocar CC / pago / caja ──────── */

IF @HayCheques = 1
BEGIN
    UPDATE ch
    SET ch.IdPago = NULL
    FROM dbo.ChequesEmitidos ch
    INNER JOIN #PagosAnular pg ON pg.Id = ch.IdPago;

    /* Limpieza: IdPago apuntando a pago inexistente o ya anulado */
    IF @HayPagos = 1
    BEGIN
        UPDATE ch
        SET ch.IdPago = NULL
        FROM dbo.ChequesEmitidos ch
        WHERE ch.IdPago IS NOT NULL
          AND (
                NOT EXISTS (SELECT 1 FROM dbo.ProveedoresPagos p WHERE p.Id = ch.IdPago)
             OR EXISTS (
                    SELECT 1 FROM dbo.ProveedoresPagos p
                    WHERE p.Id = ch.IdPago AND ISNULL(p.Anulado, 0) = 1
                )
          );
    END
END;

/* ── 3. Quitar Haber de cuenta corriente de esos pagos ────────────────────── */

IF @HayCC = 1
BEGIN
    DELETE cc
    FROM dbo.Proveedores_CuentaCorriente cc
    INNER JOIN #PagosAnular pg ON pg.Id = cc.IdMov
    WHERE cc.TipoMov = N'PAGO';

    DELETE cc
    FROM dbo.Proveedores_CuentaCorriente cc
    INNER JOIN #PagosAnular pg ON pg.IdCuentaCorriente = cc.Id
    WHERE cc.TipoMov = N'PAGO';

    DELETE cc
    FROM dbo.Proveedores_CuentaCorriente cc
    INNER JOIN #CajasAnular t ON t.IdMov = cc.IdMov
    WHERE cc.TipoMov = N'PAGO';
END;

/* ── 4. Anular pagos a proveedor ligados (no se borran) ───────────────────── */

IF @HayPagos = 1
AND COL_LENGTH(N'dbo.ProveedoresPagos', N'Anulado') IS NOT NULL
BEGIN
    UPDATE p
    SET p.Anulado = 1,
        p.FechaModifica = GETDATE()
    FROM dbo.ProveedoresPagos p
    INNER JOIN #PagosAnular pg ON pg.Id = p.Id
    WHERE ISNULL(p.Anulado, 0) = 0;
END;

/* ── 5. Anular asientos de caja (el saldo deja de incluirlos; no DELETE) ─── */

UPDATE c
SET c.Anulado = 1,
    c.MotivoAnula = LEFT(@Motivo, 200),
    c.IdUsuarioAnula = ISNULL(c.IdUsuarioAnula, c.IdUsuarioRegistra),
    c.FechaAnula = ISNULL(c.FechaAnula, GETDATE())
FROM dbo.Cajas c
INNER JOIN #CajasAnular t ON t.Id = c.Id
WHERE ISNULL(c.Anulado, 0) = 0;

COMMIT TRAN;
PRINT N'012_Tesoreria_Anular_PagosProveedor_Huerfanos aplicado. Recargá Finanzas / Cajas (Ctrl+F5).';
END
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0 ROLLBACK TRAN;
    SET @Err = ERROR_MESSAGE();
    RAISERROR(N'012_Tesoreria_Anular_PagosProveedor_Huerfanos falló: %s', 16, 1, @Err);
END CATCH;
GO

/* ============================================================================
   Opcional — borrar por Id (NO corre solo; descomentá y poné los Id).

   Orden: cheques → CC → pago (o anular) → caja.
   Preferí anular Cajas en vez de DELETE para conservar auditoría.

-- DECLARE @IdCaja INT = 1;          -- Id del asiento en Cajas
-- DECLARE @IdPago INT = NULL;       -- Id en ProveedoresPagos (si lo sabés)

-- UPDATE dbo.ChequesEmitidos SET IdPago = NULL WHERE IdPago = @IdPago;
-- DELETE FROM dbo.Proveedores_CuentaCorriente WHERE TipoMov = N'PAGO' AND IdMov = @IdPago;
-- UPDATE dbo.ProveedoresPagos SET Anulado = 1 WHERE Id = @IdPago;
-- UPDATE dbo.Cajas
--    SET Anulado = 1, MotivoAnula = N'Anulado manual 012', FechaAnula = GETDATE(),
--        IdUsuarioAnula = IdUsuarioRegistra
--  WHERE Id = @IdCaja AND ISNULL(Anulado, 0) = 0;
   ============================================================================ */
