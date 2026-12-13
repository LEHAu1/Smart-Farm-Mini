using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using SmartFarm.Domain.Entities;
using SmartFarm.Infrastructure.Identity;
using SmartFarm.Infrastructure.Persistence.Data;

namespace SmartFarm.UnitTests.Integration;

/// <summary>
/// Opt-in fixture name is supplied by the operator as a prefix plus a new 32-hex GUID.
/// The database is retained; this test never connects to or deletes any other database.
/// </summary>
public sealed class CameraUploadSqlIntegrationTests
{
    private const string EnableVariable = "SMARTFARM_CAMERA_UPLOAD_SQL_TESTS";
    private const string DatabaseVariable = "SMARTFARM_CAMERA_UPLOAD_SQL_DATABASE";

    [CameraUploadSqlFact]
    public async Task MigrationPinsNamedDisposableDatabaseAndPersistsCaptureSources()
    {
        var databaseName = Environment.GetEnvironmentVariable(DatabaseVariable);
        Assert.True(CameraUploadSqlDatabaseGuard.IsApprovedName(databaseName),
            "The SQL fixture name must be SmartFarmDeadlineCameraUpload_ followed by a 32-hex GUID.");
        var connectionString = new SqlConnectionStringBuilder
        {
            DataSource = @"(localdb)\MSSQLLocalDB",
            InitialCatalog = databaseName!,
            IntegratedSecurity = true,
            TrustServerCertificate = true,
            ConnectTimeout = 15,
            MultipleActiveResultSets = true
        }.ConnectionString;

        var masterConnectionString = new SqlConnectionStringBuilder(connectionString) { InitialCatalog = "master" }.ConnectionString;
        await using (var master = new SqlConnection(masterConnectionString))
        {
            await master.OpenAsync();
            await using var guard = master.CreateCommand();
            guard.CommandText = "SELECT DB_ID(@name);";
            guard.Parameters.AddWithValue("@name", databaseName!);
            var exists = await guard.ExecuteScalarAsync();
            Assert.True(exists is null or DBNull, $"Refusing to use pre-existing fixture database '{databaseName}'.");
        }

        var options = new DbContextOptionsBuilder<SmartFarmDbContext>().UseSqlServer(connectionString).Options;
        await using var context = new SmartFarmDbContext(options);
        await context.Database.MigrateAsync();

        Assert.Equal(databaseName, await context.Database.SqlQueryRaw<string>("SELECT DB_NAME() AS [Value]").SingleAsync());
        var migrations = (await context.Database.GetAppliedMigrationsAsync()).ToArray();
        Assert.Equal(context.Database.GetMigrations().ToArray(), migrations);
        Assert.Contains("20261208082437_AddCameraSnapshotCaptureSource", migrations);
        Assert.Equal("PROVIDER_CAPTURE", await ScalarString(context,
            "SELECT CASE WHEN dc.definition LIKE N'%PROVIDER_CAPTURE%' THEN N'PROVIDER_CAPTURE' END FROM sys.default_constraints dc JOIN sys.columns c ON c.default_object_id = dc.object_id WHERE c.object_id = OBJECT_ID(N'dbo.CameraSnapshots') AND c.name = N'CaptureSource';"));
        Assert.True(await ScalarBool(context,
            "SELECT CAST(CASE WHEN c.is_nullable = 0 AND TYPE_NAME(c.user_type_id) = N'nvarchar' AND c.max_length = 64 THEN 1 ELSE 0 END AS bit) FROM sys.columns c WHERE c.object_id = OBJECT_ID(N'dbo.CameraSnapshots') AND c.name = N'CaptureSource';"));

        var ownerId = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;
        context.Users.Add(new AppUser
        {
            Id = ownerId,
            UserName = ownerId.ToString("N"),
            NormalizedUserName = ownerId.ToString("N").ToUpperInvariant(),
            Email = ownerId.ToString("N") + "@example.test",
            NormalizedEmail = ownerId.ToString("N").ToUpperInvariant() + "@EXAMPLE.TEST",
            EmailConfirmed = true
        });
        var camera = new Camera(ownerId, "Screen upload fixture", "test-provider", null, now);
        context.Cameras.Add(camera);
        await context.SaveChangesAsync();

        var providerId = Guid.NewGuid();
        var providerFile = Guid.NewGuid().ToString("N") + ".jpg";
        await context.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO dbo.CameraSnapshots (Id, CameraId, StorageFileName, ByteLength, CreatedAtUtc) VALUES ({providerId}, {camera.Id}, {providerFile}, {100L}, {now.AddSeconds(1)});");
        var screenSnapshot = new CameraSnapshot(camera.Id, Guid.NewGuid().ToString("N") + ".jpg", 120, now.AddSeconds(2), CameraSnapshotCaptureSource.ScreenCapture);
        context.CameraSnapshots.Add(screenSnapshot);
        await context.SaveChangesAsync();

        var storedSources = await context.CameraSnapshots.AsNoTracking().Where(x => x.CameraId == camera.Id)
            .OrderBy(x => x.CreatedAtUtc).Select(x => x.CaptureSource).ToListAsync();
        Assert.Equal([CameraSnapshotCaptureSource.ProviderCapture, CameraSnapshotCaptureSource.ScreenCapture], storedSources);
    }

    private static async Task<bool> ScalarBool(SmartFarmDbContext context, string sql)
    {
        await using var command = context.Database.GetDbConnection().CreateCommand();
        command.CommandText = sql;
        if (command.Connection!.State != System.Data.ConnectionState.Open) await command.Connection.OpenAsync();
        return Convert.ToBoolean(await command.ExecuteScalarAsync());
    }

    private static async Task<string?> ScalarString(SmartFarmDbContext context, string sql)
    {
        await using var command = context.Database.GetDbConnection().CreateCommand();
        command.CommandText = sql;
        if (command.Connection!.State != System.Data.ConnectionState.Open) await command.Connection.OpenAsync();
        return Convert.ToString(await command.ExecuteScalarAsync());
    }
}

internal static class CameraUploadSqlDatabaseGuard
{
    private const string Prefix = "SmartFarmDeadlineCameraUpload_";

    public static bool IsApprovedName(string? name) =>
        name is not null && name.StartsWith(Prefix, StringComparison.Ordinal) &&
        name.Length == Prefix.Length + 32 &&
        Guid.TryParseExact(name[Prefix.Length..], "N", out _);
}

public sealed class CameraUploadSqlFactAttribute : Xunit.FactAttribute
{
    public CameraUploadSqlFactAttribute()
    {
        var name = Environment.GetEnvironmentVariable("SMARTFARM_CAMERA_UPLOAD_SQL_DATABASE");
        if (!string.Equals(Environment.GetEnvironmentVariable("SMARTFARM_CAMERA_UPLOAD_SQL_TESTS"), "1", StringComparison.Ordinal) ||
            !CameraUploadSqlDatabaseGuard.IsApprovedName(name))
        {
            Skip = "Opt in with SMARTFARM_CAMERA_UPLOAD_SQL_TESTS=1 and SMARTFARM_CAMERA_UPLOAD_SQL_DATABASE=SmartFarmDeadlineCameraUpload_<32-hex-guid> for a new disposable LocalDB name.";
        }
    }
}
