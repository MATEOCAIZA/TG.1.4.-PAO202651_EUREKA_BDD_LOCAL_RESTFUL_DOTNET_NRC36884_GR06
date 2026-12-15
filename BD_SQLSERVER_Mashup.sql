/* EurekaBank .NET - ampliacion del mashup: agencias, comercios, codigos QR y pagos.
   Se aplica sobre la base creada por BD_SQLSERVER_EurekaBank.sql y se puede ejecutar varias veces:
     sqlcmd -S localhost -E -C -f 65001 -d EurekaBank -i BD_SQLSERVER_Mashup.sql
   Contenido de un QR: EUREKABANK|PAY|<token>. Importes en USD, mayores que 0, hasta 10000 y con 2 decimales. */
SET NOCOUNT ON;
GO
IF OBJECT_ID('Agencia') IS NULL
CREATE TABLE Agencia (
  AgenciaID INT IDENTITY PRIMARY KEY, Codigo VARCHAR(15) NOT NULL UNIQUE, Nombre NVARCHAR(100) NOT NULL,
  Direccion NVARCHAR(200) NOT NULL, Ciudad NVARCHAR(80) NOT NULL, Provincia NVARCHAR(80) NOT NULL,
  Telefono VARCHAR(20) NULL, Correo VARCHAR(120) NULL, Latitud DECIMAL(10,7) NOT NULL, Longitud DECIMAL(10,7) NOT NULL,
  Horario NVARCHAR(150) NULL, Servicios NVARCHAR(500) NULL,
  Estado VARCHAR(10) NOT NULL DEFAULT 'ACTIVA' CHECK (Estado IN ('ACTIVA','INACTIVA')));
IF OBJECT_ID('Establecimiento') IS NULL
CREATE TABLE Establecimiento (
  EstablecimientoID INT IDENTITY PRIMARY KEY, Nombre NVARCHAR(120) NOT NULL, Ruc VARCHAR(20) NOT NULL UNIQUE,
  CuentaID INT NOT NULL UNIQUE REFERENCES Cuenta, Estado VARCHAR(10) NOT NULL DEFAULT 'ACTIVO',
  FechaRegistro DATETIME NOT NULL DEFAULT GETDATE());
IF OBJECT_ID('CodigoQR') IS NULL
CREATE TABLE CodigoQR (
  CodigoQRID INT IDENTITY PRIMARY KEY, EstablecimientoID INT NOT NULL REFERENCES Establecimiento,
  Token CHAR(36) NOT NULL UNIQUE, Estado VARCHAR(10) NOT NULL DEFAULT 'ACTIVO', FechaCreacion DATETIME NOT NULL DEFAULT GETDATE());
IF OBJECT_ID('Pago') IS NULL
CREATE TABLE Pago (
  PagoID INT IDENTITY PRIMARY KEY, Referencia VARCHAR(20) NOT NULL UNIQUE, CuentaOrigenID INT NOT NULL REFERENCES Cuenta,
  EstablecimientoID INT NOT NULL REFERENCES Establecimiento, CodigoQRID INT NOT NULL REFERENCES CodigoQR,
  EmpleadoID INT NOT NULL REFERENCES Empleado, Importe DECIMAL(15,2) NOT NULL CHECK (Importe > 0),
  Estado VARCHAR(12) NOT NULL DEFAULT 'COMPLETADO', ClaveIdempotencia VARCHAR(64) NOT NULL UNIQUE,
  Fecha DATETIME NOT NULL DEFAULT GETDATE());
IF OBJECT_ID('Auditoria') IS NULL
CREATE TABLE Auditoria (
  AuditoriaID INT IDENTITY PRIMARY KEY, Usuario VARCHAR(30) NOT NULL, Accion VARCHAR(40) NOT NULL,
  Detalle NVARCHAR(255) NULL, Fecha DATETIME NOT NULL DEFAULT GETDATE());
GO
-- Comercio de prueba (mismo token que la version Java) y agencias de ejemplo (datos ilustrativos)
IF NOT EXISTS (SELECT 1 FROM Cliente WHERE ClienteID = 5) INSERT Cliente VALUES (5, 'Supermercado', 'Los Andes', '1799999999');
IF NOT EXISTS (SELECT 1 FROM Cuenta WHERE CuentaID = 6) INSERT Cuenta (CuentaID, NumeroCuenta, ClienteID, SucursalID, Saldo) VALUES (6, '99000001', 5, 1, 0);
IF NOT EXISTS (SELECT 1 FROM Establecimiento WHERE Ruc = '1799999999001')
  INSERT Establecimiento (Nombre, Ruc, CuentaID) VALUES (N'Supermercado Los Andes', '1799999999001', 6);
IF NOT EXISTS (SELECT 1 FROM CodigoQR WHERE Token = 'a3f15d8e-9a21-4e72-8d51-3c7f6b2a91d0')
  INSERT CodigoQR (EstablecimientoID, Token) SELECT EstablecimientoID, 'a3f15d8e-9a21-4e72-8d51-3c7f6b2a91d0' FROM Establecimiento WHERE Ruc = '1799999999001';
MERGE Agencia AS t USING (VALUES
 ('AGE001', N'Agencia EurekaBank Centro', N'Centro Histórico de Quito', N'Quito', N'Pichincha', '022345678', 'centro@eurekabank.com', -0.2201640, -78.5123270, N'Lunes a viernes 09:00-17:00', N'Cajeros, depósitos, retiros, créditos', 'ACTIVA'),
 ('AGE002', N'Agencia EurekaBank Norte', N'Sector norte de Quito', N'Quito', N'Pichincha', '022345679', 'norte@eurekabank.com', -0.1518200, -78.4841200, N'Lunes a viernes 09:00-17:00', N'Cajeros, depósitos, retiros, atención al cliente', 'ACTIVA'),
 ('AGE003', N'Agencia EurekaBank Valle', N'Valle de Los Chillos', N'Quito', N'Pichincha', '022345680', 'valle@eurekabank.com', -0.2920000, -78.4590000, N'Lunes a viernes 09:00-17:00', N'Cajeros, depósitos, retiros, créditos', 'ACTIVA'),
 ('AGE004', N'Agencia EurekaBank ESPE', N'Av. General Rumiñahui, campus ESPE', N'Sangolquí', N'Pichincha', '022345681', 'espe@eurekabank.com', -0.3149000, -78.4433000, N'Lunes a viernes 08:30-16:30', N'Cajeros, depósitos, retiros', 'ACTIVA'),
 ('AGE005', N'Agencia EurekaBank Sur', N'Sector Quitumbe', N'Quito', N'Pichincha', '022345682', 'sur@eurekabank.com', -0.2953000, -78.5556000, N'Lunes a sábado 09:00-17:00', N'Cajeros, depósitos, retiros, créditos', 'ACTIVA'),
 ('AGE006', N'Agencia EurekaBank Cumbayá', N'Vía Interoceánica, Cumbayá', N'Quito', N'Pichincha', '022345683', 'cumbaya@eurekabank.com', -0.2005000, -78.4363000, N'Lunes a viernes 09:00-17:00', N'Cajeros, atención al cliente', 'ACTIVA'),
 ('AGE007', N'Agencia EurekaBank Mariscal', N'La Mariscal (cerrada)', N'Quito', N'Pichincha', NULL, NULL, -0.2030000, -78.4900000, NULL, NULL, 'INACTIVA')
) AS s (Codigo, Nombre, Direccion, Ciudad, Provincia, Telefono, Correo, Latitud, Longitud, Horario, Servicios, Estado)
ON t.Codigo = s.Codigo
WHEN NOT MATCHED THEN INSERT (Codigo, Nombre, Direccion, Ciudad, Provincia, Telefono, Correo, Latitud, Longitud, Horario, Servicios, Estado)
  VALUES (s.Codigo, s.Nombre, s.Direccion, s.Ciudad, s.Provincia, s.Telefono, s.Correo, s.Latitud, s.Longitud, s.Horario, s.Servicios, s.Estado);
GO
-- Token del contenido leido: acepta "EUREKABANK|PAY|<token>" o el token solo, con espacios alrededor
CREATE OR ALTER FUNCTION fn_TokenQR (@Contenido VARCHAR(200)) RETURNS CHAR(36) AS
BEGIN
  DECLARE @t VARCHAR(200) = LTRIM(RTRIM(ISNULL(@Contenido, '')));
  IF @t LIKE 'EUREKABANK|PAY|%' SET @t = SUBSTRING(@t, 16, 200);
  RETURN CASE WHEN LEN(@t) = 36 THEN @t END;
END
GO
CREATE OR ALTER PROCEDURE sp_ListarAgencias AS
  SELECT Codigo, Nombre, Direccion, Ciudad, ISNULL(Telefono, '') AS Telefono, ISNULL(Horario, '') AS Horario,
         ISNULL(Servicios, '') AS Servicios, Latitud, Longitud
  FROM Agencia WHERE Estado = 'ACTIVA' ORDER BY Codigo;
GO
CREATE OR ALTER PROCEDURE sp_ConsultarQR @Contenido VARCHAR(200) AS
  SELECT e.EstablecimientoID AS IdEstablecimiento, e.Nombre, e.Ruc, c.NumeroCuenta, 'EUREKABANK|PAY|' + q.Token AS ContenidoQr
  FROM CodigoQR q JOIN Establecimiento e ON e.EstablecimientoID = q.EstablecimientoID JOIN Cuenta c ON c.CuentaID = e.CuentaID
  WHERE q.Token = dbo.fn_TokenQR(@Contenido) AND q.Estado = 'ACTIVO' AND e.Estado = 'ACTIVO';
GO
CREATE OR ALTER PROCEDURE sp_ListarComercios AS
  SELECT e.EstablecimientoID AS IdEstablecimiento, e.Nombre, e.Ruc, c.NumeroCuenta,
         ISNULL((SELECT TOP 1 'EUREKABANK|PAY|' + q.Token FROM CodigoQR q WHERE q.EstablecimientoID = e.EstablecimientoID AND q.Estado = 'ACTIVO' ORDER BY q.CodigoQRID), '') AS ContenidoQr
  FROM Establecimiento e JOIN Cuenta c ON c.CuentaID = e.CuentaID ORDER BY e.Nombre;
GO
CREATE OR ALTER PROCEDURE sp_PagarQR @NumeroCuenta VARCHAR(10), @Contenido VARCHAR(200), @Importe DECIMAL(18,4), @Clave VARCHAR(64), @EmpleadoID INT AS
BEGIN
  SET NOCOUNT ON; SET XACT_ABORT ON;
  DECLARE @orig INT, @dest INT, @est INT, @qr INT, @saldo DECIMAL(15,2), @saldoD DECIMAL(15,2), @bloq BIT, @ref VARCHAR(20), @imp DECIMAL(15,2);
  -- Validaciones que no necesitan bloqueo
  IF LEN(ISNULL(@Clave, '')) < 8 BEGIN SELECT 0 AS Resultado, 'Clave de operación inválida' AS Mensaje, '' AS Referencia, CAST(0 AS DECIMAL(15,2)) AS SaldoNuevo; RETURN; END
  IF @Importe IS NULL OR @Importe <= 0 OR @Importe > 10000 OR @Importe <> ROUND(@Importe, 2)
  BEGIN SELECT 0 AS Resultado, 'El importe debe ser mayor a 0, hasta 10000 y con 2 decimales' AS Mensaje, '' AS Referencia, CAST(0 AS DECIMAL(15,2)) AS SaldoNuevo; RETURN; END
  SET @imp = @Importe;
  SELECT @qr = q.CodigoQRID, @est = e.EstablecimientoID, @dest = e.CuentaID
  FROM CodigoQR q JOIN Establecimiento e ON e.EstablecimientoID = q.EstablecimientoID
  WHERE q.Token = dbo.fn_TokenQR(@Contenido) AND q.Estado = 'ACTIVO' AND e.Estado = 'ACTIVO';
  IF @qr IS NULL BEGIN SELECT 0 AS Resultado, 'Código QR no válido o inactivo' AS Mensaje, '' AS Referencia, CAST(0 AS DECIMAL(15,2)) AS SaldoNuevo; RETURN; END
  SELECT @orig = CuentaID FROM Cuenta WHERE NumeroCuenta = @NumeroCuenta;
  IF @orig IS NULL BEGIN SELECT 0 AS Resultado, 'La cuenta no existe' AS Mensaje, '' AS Referencia, CAST(0 AS DECIMAL(15,2)) AS SaldoNuevo; RETURN; END
  IF @orig = @dest BEGIN SELECT 0 AS Resultado, 'No se puede pagar desde la cuenta del propio comercio' AS Mensaje, '' AS Referencia, CAST(0 AS DECIMAL(15,2)) AS SaldoNuevo; RETURN; END
  IF NOT EXISTS (SELECT 1 FROM Empleado WHERE EmpleadoID = @EmpleadoID AND Activo = 1)
  BEGIN SELECT 0 AS Resultado, 'Empleado no válido' AS Mensaje, '' AS Referencia, CAST(0 AS DECIMAL(15,2)) AS SaldoNuevo; RETURN; END

  BEGIN TRAN;
  -- Bloqueo de las dos cuentas siempre en el mismo orden para no provocar interbloqueos
  DECLARE @primera INT = CASE WHEN @orig < @dest THEN @orig ELSE @dest END, @segunda INT = CASE WHEN @orig < @dest THEN @dest ELSE @orig END;
  SELECT @bloq = 0 FROM Cuenta WITH (UPDLOCK, HOLDLOCK, ROWLOCK) WHERE CuentaID = @primera;
  SELECT @bloq = 0 FROM Cuenta WITH (UPDLOCK, HOLDLOCK, ROWLOCK) WHERE CuentaID = @segunda;
  -- Idempotencia dentro del bloqueo: un reenvio simultaneo espera y luego encuentra el pago ya hecho
  SELECT @ref = Referencia FROM Pago WHERE ClaveIdempotencia = @Clave;
  IF @ref IS NOT NULL
  BEGIN
    COMMIT;
    SELECT 1 AS Resultado, 'El pago ya estaba registrado' AS Mensaje, @ref AS Referencia, c.Saldo AS SaldoNuevo
    FROM Pago p JOIN Cuenta c ON c.CuentaID = p.CuentaOrigenID WHERE p.Referencia = @ref;
    RETURN;
  END
  SELECT @saldo = Saldo, @bloq = CASE WHEN Bloqueada = 1 AND ISNULL(BloqueadaPor, -1) <> @EmpleadoID THEN 1 ELSE 0 END FROM Cuenta WHERE CuentaID = @orig;
  IF @bloq = 1 BEGIN ROLLBACK; SELECT 0 AS Resultado, 'La cuenta está en uso por otro empleado' AS Mensaje, '' AS Referencia, @saldo AS SaldoNuevo; RETURN; END
  SELECT @saldoD = Saldo, @bloq = CASE WHEN Bloqueada = 1 AND ISNULL(BloqueadaPor, -1) <> @EmpleadoID THEN 1 ELSE 0 END FROM Cuenta WHERE CuentaID = @dest;
  IF @bloq = 1 BEGIN ROLLBACK; SELECT 0 AS Resultado, 'La cuenta del comercio está en uso por otro empleado' AS Mensaje, '' AS Referencia, @saldo AS SaldoNuevo; RETURN; END
  IF @saldo < @imp BEGIN ROLLBACK; SELECT 0 AS Resultado, 'Saldo insuficiente' AS Mensaje, '' AS Referencia, @saldo AS SaldoNuevo; RETURN; END

  SET @ref = 'QR' + FORMAT(GETDATE(), 'yyMMddHHmmss') + RIGHT('000' + CAST(ABS(CHECKSUM(NEWID())) % 10000 AS VARCHAR), 4);
  UPDATE Cuenta SET Saldo = Saldo - @imp WHERE CuentaID = @orig;
  UPDATE Cuenta SET Saldo = Saldo + @imp WHERE CuentaID = @dest;
  INSERT Movimiento (CuentaID, CuentaDestinoID, EmpleadoID, Tipo, Monto, SaldoAnterior, SaldoPosterior, NumeroOperacion)
  VALUES (@orig, @dest, @EmpleadoID, 'PagoQR', @imp, @saldo, @saldo - @imp, @ref),
         (@dest, @orig, @EmpleadoID, 'PagoQRRecibido', @imp, @saldoD, @saldoD + @imp, @ref);
  INSERT Pago (Referencia, CuentaOrigenID, EstablecimientoID, CodigoQRID, EmpleadoID, Importe, ClaveIdempotencia)
  VALUES (@ref, @orig, @est, @qr, @EmpleadoID, @imp, @Clave);
  COMMIT;
  SELECT 1 AS Resultado, 'Pago realizado' AS Mensaje, @ref AS Referencia, @saldo - @imp AS SaldoNuevo;
END
GO
CREATE OR ALTER PROCEDURE sp_HistorialPagos @NumeroCuenta VARCHAR(10) AS
  SELECT p.Referencia, p.Fecha, o.NumeroCuenta AS CuentaOrigen, e.Nombre AS Comercio, p.Importe, p.Estado
  FROM Pago p JOIN Cuenta o ON o.CuentaID = p.CuentaOrigenID JOIN Establecimiento e ON e.EstablecimientoID = p.EstablecimientoID
  JOIN Cuenta d ON d.CuentaID = e.CuentaID
  WHERE o.NumeroCuenta = @NumeroCuenta OR d.NumeroCuenta = @NumeroCuenta
  ORDER BY p.Fecha DESC, p.PagoID DESC;
GO
CREATE OR ALTER PROCEDURE sp_ReversarPago @Referencia VARCHAR(20), @Username VARCHAR(30), @Password VARCHAR(100) AS
BEGIN
  SET NOCOUNT ON; SET XACT_ABORT ON;
  DECLARE @emp INT, @pago INT, @orig INT, @dest INT, @imp DECIMAL(15,2), @estado VARCHAR(12), @saldo DECIMAL(15,2), @saldoD DECIMAL(15,2), @bloq BIT, @op VARCHAR(20);
  SELECT @emp = EmpleadoID FROM Empleado WHERE Username = @Username AND PasswordHash = HASHBYTES('SHA2_256', @Password) AND Activo = 1;
  IF @emp IS NULL BEGIN SELECT 0 AS Resultado, 'Usuario o clave de empleado incorrectos' AS Mensaje; RETURN; END
  SELECT @pago = p.PagoID, @orig = p.CuentaOrigenID, @dest = e.CuentaID, @imp = p.Importe
  FROM Pago p JOIN Establecimiento e ON e.EstablecimientoID = p.EstablecimientoID WHERE p.Referencia = @Referencia;
  IF @pago IS NULL BEGIN SELECT 0 AS Resultado, 'El pago no existe' AS Mensaje; RETURN; END

  BEGIN TRAN;
  DECLARE @primera INT = CASE WHEN @orig < @dest THEN @orig ELSE @dest END, @segunda INT = CASE WHEN @orig < @dest THEN @dest ELSE @orig END;
  SELECT @bloq = 0 FROM Cuenta WITH (UPDLOCK, HOLDLOCK, ROWLOCK) WHERE CuentaID = @primera;
  SELECT @bloq = 0 FROM Cuenta WITH (UPDLOCK, HOLDLOCK, ROWLOCK) WHERE CuentaID = @segunda;
  SELECT @estado = Estado FROM Pago WITH (UPDLOCK) WHERE PagoID = @pago;
  IF @estado <> 'COMPLETADO' BEGIN ROLLBACK; SELECT 0 AS Resultado, 'El pago ya fue reversado' AS Mensaje; RETURN; END
  SELECT @saldo = Saldo FROM Cuenta WHERE CuentaID = @orig;
  SELECT @saldoD = Saldo, @bloq = CASE WHEN Bloqueada = 1 AND ISNULL(BloqueadaPor, -1) <> @emp THEN 1 ELSE 0 END FROM Cuenta WHERE CuentaID = @dest;
  IF @bloq = 1 OR EXISTS (SELECT 1 FROM Cuenta WHERE CuentaID = @orig AND Bloqueada = 1 AND ISNULL(BloqueadaPor, -1) <> @emp)
  BEGIN ROLLBACK; SELECT 0 AS Resultado, 'Una de las cuentas está en uso por otro empleado' AS Mensaje; RETURN; END
  IF @saldoD < @imp BEGIN ROLLBACK; SELECT 0 AS Resultado, 'El comercio no tiene saldo suficiente para el reverso' AS Mensaje; RETURN; END

  SET @op = 'RV' + FORMAT(GETDATE(), 'yyMMddHHmmss') + RIGHT('000' + CAST(ABS(CHECKSUM(NEWID())) % 10000 AS VARCHAR), 4);
  UPDATE Cuenta SET Saldo = Saldo - @imp WHERE CuentaID = @dest;
  UPDATE Cuenta SET Saldo = Saldo + @imp WHERE CuentaID = @orig;
  INSERT Movimiento (CuentaID, CuentaDestinoID, EmpleadoID, Tipo, Monto, SaldoAnterior, SaldoPosterior, NumeroOperacion)
  VALUES (@dest, @orig, @emp, 'ReversoQR', @imp, @saldoD, @saldoD - @imp, @op),
         (@orig, @dest, @emp, 'ReversoQRRecibido', @imp, @saldo, @saldo + @imp, @op);
  UPDATE Pago SET Estado = 'REVERSADO' WHERE PagoID = @pago;
  INSERT Auditoria (Usuario, Accion, Detalle) VALUES (@Username, 'REVERSO_PAGO_QR', CONCAT('Pago ', @Referencia, ' por ', @imp, ' USD; operación ', @op));
  COMMIT;
  SELECT 1 AS Resultado, 'Pago reversado' AS Mensaje;
END
GO
CREATE OR ALTER PROCEDURE sp_RegistrarComercio @Nombre NVARCHAR(120), @Ruc VARCHAR(20), @NumeroCuenta VARCHAR(10) AS
BEGIN
  SET NOCOUNT ON; SET XACT_ABORT ON;
  DECLARE @cta INT, @est INT, @token CHAR(36) = LOWER(CONVERT(CHAR(36), NEWID()));
  SET @Nombre = LTRIM(RTRIM(@Nombre)); SET @Ruc = LTRIM(RTRIM(@Ruc));
  IF ISNULL(@Nombre, '') = '' BEGIN SELECT 0 AS Resultado, 'El nombre es obligatorio' AS Mensaje, '' AS ContenidoQr; RETURN; END
  IF LEN(ISNULL(@Ruc, '')) <> 13 OR @Ruc LIKE '%[^0-9]%' BEGIN SELECT 0 AS Resultado, 'El RUC debe tener 13 dígitos' AS Mensaje, '' AS ContenidoQr; RETURN; END
  SELECT @cta = CuentaID FROM Cuenta WHERE NumeroCuenta = @NumeroCuenta;
  IF @cta IS NULL BEGIN SELECT 0 AS Resultado, 'La cuenta no existe' AS Mensaje, '' AS ContenidoQr; RETURN; END
  BEGIN TRAN;
  IF EXISTS (SELECT 1 FROM Establecimiento WITH (UPDLOCK, HOLDLOCK) WHERE Ruc = @Ruc)
  BEGIN ROLLBACK; SELECT 0 AS Resultado, 'Ya existe un comercio con ese RUC' AS Mensaje, '' AS ContenidoQr; RETURN; END
  IF EXISTS (SELECT 1 FROM Establecimiento WITH (UPDLOCK, HOLDLOCK) WHERE CuentaID = @cta)
  BEGIN ROLLBACK; SELECT 0 AS Resultado, 'Esa cuenta ya recibe pagos de otro comercio' AS Mensaje, '' AS ContenidoQr; RETURN; END
  INSERT Establecimiento (Nombre, Ruc, CuentaID) VALUES (@Nombre, @Ruc, @cta);
  SET @est = SCOPE_IDENTITY();
  INSERT CodigoQR (EstablecimientoID, Token) VALUES (@est, @token);
  COMMIT;
  SELECT 1 AS Resultado, 'Comercio registrado' AS Mensaje, 'EUREKABANK|PAY|' + @token AS ContenidoQr;
END
GO
