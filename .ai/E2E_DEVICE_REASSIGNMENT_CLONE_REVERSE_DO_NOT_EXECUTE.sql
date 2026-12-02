/*
    PREPARED ONLY — DO NOT EXECUTE UNTIL BACKUP, RESTORE AND REHEARSAL ARE SEPARATELY AUTHORIZED.
    One-time reversal of the FARM-ESP32-001 ownership transfer in the disposable
    SmartFarmMini_E2E_Rehearsal_20261126_dba34c7c database. This is not a production rollback.

    Before a separately approved rehearsal: create and verify the backup/clone,
    verify exact clone identity and fresh reading counts, keep it disconnected
    from Backend/MQTT/hardware, and set @RehearsalExecutionApproved=1 only after
    explicit approval. Current identity/count values are prepared but provisional.
*/
SET NOCOUNT ON;
SET XACT_ABORT ON;

DECLARE @ExpectedDatabase sysname = N'SmartFarmMini_E2E_Rehearsal_20261126_dba34c7c';
DECLARE @RehearsalExecutionApproved bit = 0; -- default-off; change only after separate approval
DECLARE @ExpectedDeviceCode nvarchar(50) = N'FARM-ESP32-001';
DECLARE @ExpectedDeviceId uniqueidentifier = '6816241C-4666-4B2B-B2DE-DA23796B4CC1';
DECLARE @ExpectedCurrentOwnerId uniqueidentifier = 'c9d5a119-4313-4664-84f6-d768e37885c4'; -- verified target owner
DECLARE @ExpectedCurrentOwnerEmail nvarchar(256) = N'farm-e2e-target-b67cf1dc9637@example.test'; -- verified target email
DECLARE @RestoreOwnerId uniqueidentifier = '05A9A1F0-0133-43B7-837E-FB8CA0F6B82D';
DECLARE @ExpectedRestoreOwnerEmail nvarchar(256) = N'esp32-e2e-d8a1911bc57b464f811057731c600505@example.test';
DECLARE @ExpectedReadingCount bigint = 2166; -- preflight value; verify clone after restore

IF DB_NAME() <> @ExpectedDatabase
    THROW 51100, 'Wrong database. No ownership reversal was performed.', 1;

IF @RehearsalExecutionApproved IS NULL OR @RehearsalExecutionApproved <> 1
    THROW 51109, 'Clone reversal rehearsal is not explicitly enabled. No ownership reversal was performed.', 1;

IF @ExpectedCurrentOwnerId IS NULL
   OR NULLIF(LTRIM(RTRIM(@ExpectedCurrentOwnerEmail)), N'') IS NULL
   OR @ExpectedReadingCount IS NULL
    THROW 51101, 'Post-transfer owner or reading snapshot is not filled in. No ownership reversal was performed.', 1;

IF @ExpectedCurrentOwnerId = @RestoreOwnerId
    THROW 51102, 'Current and restore owners are identical. No ownership reversal was performed.', 1;

SET TRANSACTION ISOLATION LEVEL SERIALIZABLE;

BEGIN TRY
    BEGIN TRANSACTION;

    DECLARE @NowUtc datetimeoffset(7) = TODATETIMEOFFSET(SYSUTCDATETIME(), '+00:00');
    DECLARE @DeviceCount int;
    DECLARE @CurrentDeviceId uniqueidentifier;
    DECLARE @CurrentOwnerId uniqueidentifier;
    DECLARE @CurrentOwnerEmail nvarchar(256);
    DECLARE @RestoreOwnerEmail nvarchar(256);
    DECLARE @RestoreOwnerEmailConfirmed bit;
    DECLARE @RestoreOwnerLockoutEnd datetimeoffset(7);
    DECLARE @IsActive bit;
    DECLARE @IsDeleted bit;
    DECLARE @BeforeEvidence TABLE
    (
        EvidencePhase nvarchar(10), DeviceId uniqueidentifier, DeviceCode nvarchar(50),
        OwnerId uniqueidentifier, OwnerEmail nvarchar(256), IsActive bit, SensorReadingCount bigint
    );
    DECLARE @AfterEvidence TABLE
    (
        EvidencePhase nvarchar(10), DeviceId uniqueidentifier, DeviceCode nvarchar(50),
        OwnerId uniqueidentifier, OwnerEmail nvarchar(256), IsActive bit, SensorReadingCount bigint
    );

    SELECT @DeviceCount = COUNT(*)
    FROM dbo.Devices WITH (UPDLOCK, HOLDLOCK)
    WHERE DeviceCode = @ExpectedDeviceCode;

    IF @DeviceCount <> 1
        THROW 51103, 'DeviceCode is missing or duplicated. No ownership reversal was performed.', 1;

    SELECT
        @CurrentDeviceId = d.Id,
        @CurrentOwnerId = d.OwnerId,
        @CurrentOwnerEmail = currentOwner.Email,
        @RestoreOwnerEmail = restoreOwner.Email,
        @RestoreOwnerEmailConfirmed = restoreOwner.EmailConfirmed,
        @RestoreOwnerLockoutEnd = restoreOwner.LockoutEnd,
        @IsActive = d.IsActive,
        @IsDeleted = d.IsDeleted
    FROM dbo.Devices AS d WITH (UPDLOCK, HOLDLOCK)
    LEFT JOIN dbo.AspNetUsers AS currentOwner WITH (HOLDLOCK) ON currentOwner.Id = d.OwnerId
    LEFT JOIN dbo.AspNetUsers AS restoreOwner WITH (UPDLOCK, HOLDLOCK) ON restoreOwner.Id = @RestoreOwnerId
    WHERE d.DeviceCode = @ExpectedDeviceCode;

    IF @CurrentDeviceId IS NULL
       OR @CurrentDeviceId <> @ExpectedDeviceId
       OR @CurrentOwnerId IS NULL
       OR @CurrentOwnerId <> @ExpectedCurrentOwnerId
       OR @CurrentOwnerEmail IS NULL
       OR LOWER(@CurrentOwnerEmail) <> LOWER(@ExpectedCurrentOwnerEmail)
       OR @RestoreOwnerEmail IS NULL
       OR LOWER(@RestoreOwnerEmail) <> LOWER(@ExpectedRestoreOwnerEmail)
       OR @RestoreOwnerEmailConfirmed IS NULL
       OR @RestoreOwnerEmailConfirmed <> 1
       OR (@RestoreOwnerLockoutEnd IS NOT NULL AND @RestoreOwnerLockoutEnd > @NowUtc)
       OR @IsActive IS NULL
       OR @IsActive <> 1
       OR @IsDeleted IS NULL
       OR @IsDeleted <> 0
        THROW 51104, 'Device identity, current owner, restore owner, or active state differs from preflight. No ownership reversal was performed.', 1;

    DECLARE @ReadingSnapshot TABLE
    (
        Id uniqueidentifier NOT NULL PRIMARY KEY,
        DeviceId uniqueidentifier NOT NULL,
        SensorType tinyint NOT NULL,
        MessageId uniqueidentifier NULL,
        Value decimal(10,2) NOT NULL,
        Unit nvarchar(20) NOT NULL,
        RecordedAtUtc datetimeoffset(7) NOT NULL,
        ReceivedAtUtc datetimeoffset(7) NOT NULL
    );

    INSERT INTO @ReadingSnapshot
        (Id, DeviceId, SensorType, MessageId, Value, Unit, RecordedAtUtc, ReceivedAtUtc)
    SELECT Id, DeviceId, SensorType, MessageId, Value, Unit, RecordedAtUtc, ReceivedAtUtc
    FROM dbo.SensorReadings WITH (HOLDLOCK)
    WHERE DeviceId = @ExpectedDeviceId;

    DECLARE @BeforeReadingCount bigint;
    SELECT @BeforeReadingCount = COUNT_BIG(*) FROM @ReadingSnapshot;
    IF @BeforeReadingCount <> @ExpectedReadingCount
        THROW 51105, 'SensorReading count changed since preflight. Rerun preflight; no ownership reversal was performed.', 1;

    INSERT INTO @BeforeEvidence
        (EvidencePhase, DeviceId, DeviceCode, OwnerId, OwnerEmail, IsActive, SensorReadingCount)
    VALUES
        (N'BEFORE', @CurrentDeviceId, @ExpectedDeviceCode, @CurrentOwnerId,
         @CurrentOwnerEmail, @IsActive, @BeforeReadingCount);

    UPDATE dbo.Devices
       SET OwnerId = @RestoreOwnerId,
           UpdatedAtUtc = @NowUtc
     WHERE Id = @ExpectedDeviceId
       AND DeviceCode = @ExpectedDeviceCode
       AND OwnerId = @ExpectedCurrentOwnerId
       AND IsActive = 1
       AND IsDeleted = 0;

    IF @@ROWCOUNT <> 1
        THROW 51106, 'Conditional reverse ownership update affected other than one row. Transaction will roll back.', 1;

    IF EXISTS (
        SELECT Id, DeviceId, SensorType, MessageId, Value, Unit, RecordedAtUtc, ReceivedAtUtc
        FROM @ReadingSnapshot
        EXCEPT
        SELECT Id, DeviceId, SensorType, MessageId, Value, Unit, RecordedAtUtc, ReceivedAtUtc
        FROM dbo.SensorReadings WITH (HOLDLOCK)
        WHERE DeviceId = @ExpectedDeviceId
    ) OR EXISTS (
        SELECT Id, DeviceId, SensorType, MessageId, Value, Unit, RecordedAtUtc, ReceivedAtUtc
        FROM dbo.SensorReadings WITH (HOLDLOCK)
        WHERE DeviceId = @ExpectedDeviceId
        EXCEPT
        SELECT Id, DeviceId, SensorType, MessageId, Value, Unit, RecordedAtUtc, ReceivedAtUtc
        FROM @ReadingSnapshot
    )
        THROW 51107, 'SensorReading rows changed during reversal. Transaction will roll back.', 1;

    IF NOT EXISTS (
        SELECT 1
        FROM dbo.Devices WITH (HOLDLOCK)
        WHERE Id = @ExpectedDeviceId
          AND DeviceCode = @ExpectedDeviceCode
          AND OwnerId = @RestoreOwnerId
          AND IsActive = 1
          AND IsDeleted = 0
    )
        THROW 51108, 'Post-update restore-owner check failed. Transaction will roll back.', 1;

    INSERT INTO @AfterEvidence
        (EvidencePhase, DeviceId, DeviceCode, OwnerId, OwnerEmail, IsActive, SensorReadingCount)
    SELECT N'AFTER', d.Id, d.DeviceCode, d.OwnerId, u.Email, d.IsActive, @BeforeReadingCount
    FROM dbo.Devices AS d WITH (HOLDLOCK)
    JOIN dbo.AspNetUsers AS u WITH (HOLDLOCK) ON u.Id = d.OwnerId
    WHERE d.Id = @ExpectedDeviceId;

    COMMIT TRANSACTION;
    SET TRANSACTION ISOLATION LEVEL READ COMMITTED;
    SELECT * FROM @BeforeEvidence;
    SELECT * FROM @AfterEvidence;
END TRY
BEGIN CATCH
    IF XACT_STATE() <> 0
        ROLLBACK TRANSACTION;
    SET TRANSACTION ISOLATION LEVEL READ COMMITTED;
    THROW;
END CATCH;
