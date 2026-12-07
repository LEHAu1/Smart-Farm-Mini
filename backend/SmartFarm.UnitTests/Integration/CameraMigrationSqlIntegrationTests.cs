using System.Data.Common;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using SmartFarm.Domain.Entities;
using SmartFarm.Domain.Enums;
using SmartFarm.Infrastructure.Identity;
using SmartFarm.Infrastructure.Persistence.Data;

namespace SmartFarm.UnitTests.Integration;

/// <summary>
/// Opt-in disposable LocalDB rehearsal. It creates a new random database and never targets a shared DB.
/// Set SMARTFARM_CAMERA_SQL_TESTS=1 on an authorized Windows host to run.
/// </summary>
public sealed class CameraMigrationSqlIntegrationTests
{
    private const string HistoricalMigration = "20261204120000_AddTelemetryAlertResolutionAndActiveIndex";
    private const string CameraMigration = "20261205100738_AddCameraMonitoring";

    private readonly Xunit.Abstractions.ITestOutputHelper _output;

    public CameraMigrationSqlIntegrationTests(Xunit.Abstractions.ITestOutputHelper output) => _output = output;

    [CameraSqlFact]
    public async Task FreshLocalDbMigrationsPersistCameraOwnershipAndRollbackOnDisposableDatabase()
    {
        var databaseName = "SmartFarmMini_CameraTest_" + Guid.NewGuid().ToString("N");
        _output.WriteLine($"Disposable LocalDB fixture (retained): {databaseName}");
        var connectionString = new SqlConnectionStringBuilder
        {
            DataSource = @"(localdb)\MSSQLLocalDB",
            InitialCatalog = databaseName,
            IntegratedSecurity = true,
            TrustServerCertificate = true,
            ConnectTimeout = 15,
            MultipleActiveResultSets = true
        }.ConnectionString;
        await AssertDatabaseDoesNotExist(databaseName);

        var options = new DbContextOptionsBuilder<SmartFarmDbContext>().UseSqlServer(connectionString).Options;
        await using var context = new SmartFarmDbContext(options);
        await context.Database.MigrateAsync();

        Assert.Equal(databaseName, await context.Database.SqlQueryRaw<string>("SELECT DB_NAME() AS [Value]").SingleAsync());
        var applied = await context.Database.GetAppliedMigrationsAsync();
        Assert.Equal(11, applied.Count());
        Assert.Contains(applied, migration => migration == CameraMigration);
        Assert.True(await ScalarBool(context, "SELECT CAST(CASE WHEN OBJECT_ID(N'dbo.Cameras', N'U') IS NOT NULL AND OBJECT_ID(N'dbo.CameraSnapshots', N'U') IS NOT NULL THEN 1 ELSE 0 END AS bit)"));
        Assert.True(await ScalarBool(context, "SELECT CAST(CASE WHEN EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_Cameras_Devices_AssociatedDeviceId_OwnerId') THEN 1 ELSE 0 END AS bit)"));

        var ownerId = Guid.NewGuid();
        var otherOwnerId = Guid.NewGuid();
        var deviceId = Guid.NewGuid();
        var otherDeviceId = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;
        context.Users.AddRange(CreateUser(ownerId), CreateUser(otherOwnerId));
        context.Devices.AddRange(
            new Device(ownerId, "CAMERA-SQL-OWNER-A", "Owner A device", now),
            new Device(otherOwnerId, "CAMERA-SQL-OWNER-B", "Owner B device", now));
        await context.SaveChangesAsync();
        deviceId = await context.Devices.Where(x => x.OwnerId == ownerId).Select(x => x.Id).SingleAsync();
        otherDeviceId = await context.Devices.Where(x => x.OwnerId == otherOwnerId).Select(x => x.Id).SingleAsync();

        var camera = new Camera(ownerId, "Rehearsal camera", "test-provider", deviceId, now);
        camera.Update("Rehearsal camera", "test-provider", deviceId, true, now.AddSeconds(1));
        context.Cameras.Add(camera);
        var snapshot = new CameraSnapshot(camera.Id, Guid.NewGuid().ToString("N") + ".jpg", 128, now.AddSeconds(2));
        context.CameraSnapshots.Add(snapshot);
        await context.SaveChangesAsync();

        Assert.Equal(ownerId, await context.Cameras.AsNoTracking().Where(x => x.Id == camera.Id).Select(x => x.OwnerId).SingleAsync());
        Assert.Equal(128, await context.CameraSnapshots.AsNoTracking().Where(x => x.CameraId == camera.Id).Select(x => x.ByteLength).SingleAsync());

        await using (var otherContext = new SmartFarmDbContext(options))
        {
            var wrongOwnerCamera = new Camera(ownerId, "Cross-owner probe", "test-provider", otherDeviceId, now.AddSeconds(3));
            otherContext.Cameras.Add(wrongOwnerCamera);
            await Assert.ThrowsAsync<DbUpdateException>(() => otherContext.SaveChangesAsync());
        }

        var migrations = context.Database.GetService<IMigrator>();
        var appliedMigrations = applied.ToArray();
        var cameraMigrationIndex = Array.FindIndex(
            appliedMigrations,
            migration => migration == CameraMigration);
        Assert.True(cameraMigrationIndex > 0, "The camera migration must have a prior migration to roll back to.");
        var prior = appliedMigrations[cameraMigrationIndex - 1];
        await migrations.MigrateAsync(prior);
        Assert.False(await ScalarBool(context, "SELECT CAST(CASE WHEN OBJECT_ID(N'dbo.Cameras', N'U') IS NOT NULL THEN 1 ELSE 0 END AS bit)"));
        Assert.True(await context.Users.AsNoTracking().AnyAsync(user => user.Id == ownerId));
        Assert.Equal("CAMERA-SQL-OWNER-A", await context.Devices.AsNoTracking()
            .Where(device => device.Id == deviceId)
            .Select(device => device.DeviceCode)
            .SingleAsync());
        await migrations.MigrateAsync();
        Assert.True(await ScalarBool(context, "SELECT CAST(CASE WHEN OBJECT_ID(N'dbo.Cameras', N'U') IS NOT NULL THEN 1 ELSE 0 END AS bit)"));
    }

    [CameraSqlFact]
    public async Task UpgradeFromEightMigrationSchemaPreservesDeviceAndReadings()
    {
        var databaseName = "SmartFarmMini_UpgradeTest_" + Guid.NewGuid().ToString("N");
        _output.WriteLine($"Disposable LocalDB upgrade fixture (retained): {databaseName}");
        var connectionString = new SqlConnectionStringBuilder
        {
            DataSource = @"(localdb)\MSSQLLocalDB",
            InitialCatalog = databaseName,
            IntegratedSecurity = true,
            TrustServerCertificate = true,
            ConnectTimeout = 15,
            MultipleActiveResultSets = true
        }.ConnectionString;
        await AssertDatabaseDoesNotExist(databaseName);

        var options = new DbContextOptionsBuilder<SmartFarmDbContext>().UseSqlServer(connectionString).Options;
        await using var context = new SmartFarmDbContext(options);
        var migrator = context.Database.GetService<IMigrator>();
        await migrator.MigrateAsync(HistoricalMigration);

        var appliedBeforeUpgrade = (await context.Database.GetAppliedMigrationsAsync()).ToArray();
        Assert.Equal(8, appliedBeforeUpgrade.Length);
        Assert.Equal(HistoricalMigration, appliedBeforeUpgrade[^1]);
        Assert.False(await ScalarBool(context, "SELECT CAST(CASE WHEN OBJECT_ID(N'dbo.Cameras', N'U') IS NOT NULL THEN 1 ELSE 0 END AS bit)"));

        var ownerId = Guid.NewGuid();
        var createdAt = DateTimeOffset.UtcNow;
        var device = new Device(ownerId, "UPGRADE-PHASE3-DEVICE", "Historical schema device", createdAt);
        var reading = new SensorReading(device.Id, SensorType.AirTemperature, 24.5m, "°C", createdAt, createdAt);
        context.Users.Add(CreateUser(ownerId));
        context.Devices.Add(device);
        context.SensorReadings.Add(reading);
        await context.SaveChangesAsync();

        await migrator.MigrateAsync();

        var appliedAfterUpgrade = (await context.Database.GetAppliedMigrationsAsync()).ToArray();
        Assert.Equal(11, appliedAfterUpgrade.Length);
        Assert.Equal("20261207142449_AddAutomaticIrrigationEvaluationHistory", appliedAfterUpgrade[^1]);
        Assert.True(await ScalarBool(context, "SELECT CAST(CASE WHEN OBJECT_ID(N'dbo.Cameras', N'U') IS NOT NULL AND OBJECT_ID(N'dbo.IrrigationEvaluationHistory', N'U') IS NOT NULL THEN 1 ELSE 0 END AS bit)"));
        Assert.True(await ScalarBool(context, "SELECT CAST(CASE WHEN COL_LENGTH(N'dbo.DeviceCommands', N'DispatchAttemptCount') IS NOT NULL AND COL_LENGTH(N'dbo.DeviceCommands', N'DispatchLeaseOwnerId') IS NOT NULL AND COL_LENGTH(N'dbo.DeviceCommands', N'DispatchLeaseUntilUtc') IS NOT NULL AND COL_LENGTH(N'dbo.DeviceCommands', N'ExpiresAtUtc') IS NOT NULL AND COL_LENGTH(N'dbo.DeviceCommands', N'IdempotencyKey') IS NOT NULL AND COL_LENGTH(N'dbo.DeviceCommands', N'IrrigationLogId') IS NOT NULL AND COL_LENGTH(N'dbo.IrrigationLogs', N'DeviceReportedCompleted') IS NOT NULL THEN 1 ELSE 0 END AS bit)"));
        Assert.Equal(device.DeviceCode, await context.Devices.AsNoTracking().Where(x => x.Id == device.Id).Select(x => x.DeviceCode).SingleAsync());
        var persistedReading = await context.SensorReadings.AsNoTracking().SingleAsync(x => x.Id == reading.Id);
        Assert.Equal(device.Id, persistedReading.DeviceId);
        Assert.Equal(SensorType.AirTemperature, persistedReading.SensorType);
        Assert.Equal(24.5m, persistedReading.Value);
        Assert.Equal(createdAt, persistedReading.RecordedAtUtc);
    }

    private static AppUser CreateUser(Guid id) => new()
    {
        Id = id,
        UserName = id.ToString("N"),
        NormalizedUserName = id.ToString("N").ToUpperInvariant(),
        Email = id.ToString("N") + "@example.test",
        NormalizedEmail = id.ToString("N").ToUpperInvariant() + "@EXAMPLE.TEST",
        EmailConfirmed = true
    };

    private static async Task AssertDatabaseDoesNotExist(string databaseName)
    {
        var master = new SqlConnectionStringBuilder
        {
            DataSource = @"(localdb)\MSSQLLocalDB",
            InitialCatalog = "master",
            IntegratedSecurity = true,
            TrustServerCertificate = true,
            ConnectTimeout = 15
        }.ConnectionString;
        await using var connection = new SqlConnection(master);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT DB_ID(@databaseName)";
        command.Parameters.Add(new SqlParameter("@databaseName", databaseName));
        var value = await command.ExecuteScalarAsync();
        Assert.True(value is null or DBNull, "The randomly named camera fixture database already exists; refusing to use it.");
    }

    private static async Task<bool> ScalarBool(SmartFarmDbContext context, string sql)
    {
        await using var command = context.Database.GetDbConnection().CreateCommand();
        command.CommandText = sql;
        if (command.Connection!.State != System.Data.ConnectionState.Open) await command.Connection.OpenAsync();
        return Convert.ToBoolean(await command.ExecuteScalarAsync());
    }
}

/// <summary>Skips at discovery unless the operator explicitly opts into creating a unique LocalDB fixture.</summary>
public sealed class CameraSqlFactAttribute : FactAttribute
{
    public CameraSqlFactAttribute()
    {
        if (!string.Equals(Environment.GetEnvironmentVariable("SMARTFARM_CAMERA_SQL_TESTS"), "1", StringComparison.Ordinal))
            Skip = "Set SMARTFARM_CAMERA_SQL_TESTS=1 to run isolated camera LocalDB migration integration tests.";
    }
}
