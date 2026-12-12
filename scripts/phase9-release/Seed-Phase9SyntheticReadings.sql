/*
 * Phase 9 local demo fixture only.
 * Run only against SmartFarmMini_Phase9_Demo_6C12A4F9 after verifying the account/device.
 * These rows are synthetic and do not represent MQTT or physical sensor evidence.
 * The device is intentionally kept offline and no command is created.
 */
SET NOCOUNT ON;
SET XACT_ABORT ON;
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_PADDING ON;
SET ANSI_WARNINGS ON;
SET ARITHABORT ON;
SET CONCAT_NULL_YIELDS_NULL ON;

IF DB_NAME() <> N'SmartFarmMini_Phase9_Demo_6C12A4F9'
    THROW 51000, 'Refusing to seed a database outside the exact Phase 9 demo database.', 1;
IF @@SERVERNAME <> N'$(ExpectedServerName)'
    THROW 51006, 'SQL Server identity did not match the verified LocalDB instance.', 1;

DECLARE @OwnerId uniqueidentifier;
DECLARE @DeviceId uniqueidentifier;
DECLARE @UserCount int;
DECLARE @DeviceCount int;
DECLARE @Now datetimeoffset(7) = TODATETIMEOFFSET(SYSUTCDATETIME(), '+00:00');

BEGIN TRY
    BEGIN TRANSACTION;

    SELECT @UserCount = COUNT(*), @OwnerId = MAX(Id)
    FROM dbo.AspNetUsers WITH (UPDLOCK, HOLDLOCK)
    WHERE UserName = N'p9demo-6c12a4f9'
      AND Email = N'p9demo-6c12a4f9@example.test';

    IF @UserCount <> 1 OR @OwnerId IS NULL
        THROW 51001, 'Expected exactly one Phase 9 demo account.', 1;

    SELECT @DeviceCount = COUNT(*), @DeviceId = MAX(Id)
    FROM dbo.Devices WITH (UPDLOCK, HOLDLOCK)
    WHERE DeviceCode = N'FARM-P9-SIM-6C12A4F9'
      AND OwnerId = @OwnerId
      AND Name = N'SIMULATED DEMO DEVICE'
      AND IsActive = 1
      AND IsOnline = 0;

    IF @DeviceCount <> 1 OR @DeviceId IS NULL
        THROW 51002, 'Expected exactly one active, offline, correctly owned synthetic device.', 1;

    IF EXISTS (SELECT 1 FROM dbo.SensorReadings WITH (UPDLOCK, HOLDLOCK) WHERE DeviceId = @DeviceId)
        THROW 51003, 'Synthetic readings already exist for this device; refusing to duplicate fixture rows.', 1;

    IF EXISTS (SELECT 1 FROM dbo.DeviceCommands WITH (UPDLOCK, HOLDLOCK))
        THROW 51004, 'Command table must remain empty for the Release B demo fixture.', 1;

    DECLARE @Samples TABLE
    (
        SensorType tinyint NOT NULL,
        SampleValue decimal(10,2) NOT NULL,
        Unit nvarchar(20) NOT NULL,
        MinutesAgo int NOT NULL
    );

    INSERT INTO @Samples (SensorType, SampleValue, Unit, MinutesAgo)
    VALUES
        (2, 26.10, N'°C', 6), (2, 26.40, N'°C', 3), (2, 26.70, N'°C', 0),
        (3, 61.20, N'%', 6),  (3, 60.80, N'%', 3),  (3, 61.00, N'%', 0),
        (5, 100.00, N'%', 6), (5, 100.00, N'%', 3), (5, 100.00, N'%', 0);

    INSERT INTO dbo.SensorReadings
        (Id, DeviceId, SensorType, Value, Unit, RecordedAtUtc, ReceivedAtUtc, MessageId)
    SELECT
        NEWID(),
        @DeviceId,
        s.SensorType,
        s.SampleValue,
        s.Unit,
        DATEADD(SECOND, -1, DATEADD(MINUTE, -s.MinutesAgo, @Now)),
        DATEADD(MINUTE, -s.MinutesAgo, @Now),
        NEWID()
    FROM @Samples AS s;

    IF @@ROWCOUNT <> 9
        THROW 51005, 'Expected exactly nine synthetic SensorReadings rows.', 1;

    COMMIT TRANSACTION;
    SELECT N'PHASE9_SYNTHETIC_FIXTURE_SEEDED' AS Result,
           DB_NAME() AS DatabaseName,
           @DeviceId AS DeviceId,
           (SELECT COUNT(*) FROM dbo.SensorReadings WHERE DeviceId = @DeviceId) AS SyntheticReadingCount,
           (SELECT COUNT(*) FROM dbo.DeviceCommands) AS DeviceCommandCount;
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
    THROW;
END CATCH;
