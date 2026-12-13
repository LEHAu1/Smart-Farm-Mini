using System.Data;
using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SmartFarm.Infrastructure.Persistence.Data;
using SmartFarm.Application.Services;

namespace SmartFarm.WebAPI.BackgroundServices;

/// <summary>
/// Opt-in retention worker for one dedicated demo LocalDB. It deliberately
/// avoids migrations, camera files, accounts, devices, active alerts and all
/// device commands. Each table is limited to one bounded delete batch per run.
/// </summary>
public sealed class DemoRetentionHostedService(
    IServiceScopeFactory scopeFactory,
    IOptions<DemoRetentionOptions> configuredOptions,
    IOptions<CameraMonitoringOptions> cameraOptions,
    IHostEnvironment environment,
    ILogger<DemoRetentionHostedService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var options = configuredOptions.Value;
        if (!options.Enabled)
        {
            logger.LogInformation("Demo retention is disabled.");
            return;
        }

        if (!environment.IsProduction())
        {
            logger.LogError("Demo retention was enabled outside Production; worker failed closed.");
            return;
        }

        try
        {
            options.Validate();
        }
        catch (Exception exception) when (exception is InvalidOperationException or ArgumentException)
        {
            logger.LogError("Demo retention configuration is invalid ({ExceptionType}); worker failed closed.", exception.GetType().Name);
            return;
        }

        try
        {
            await Task.Delay(TimeSpan.FromMinutes(options.InitialDelayMinutes), stoppingToken);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            return;
        }

        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(options.IntervalMinutes));
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var deleted = await RunOneBatchAsync(options, stoppingToken);
                var removedTemporaryFiles = CleanupStaleSnapshotTemps(options, cameraOptions.Value);
                if (deleted > 0)
                    logger.LogInformation("Demo retention removed {DeletedRows} eligible expired rows in bounded batches.", deleted);
                if (removedTemporaryFiles > 0)
                    logger.LogInformation("Demo retention removed {TemporaryFiles} stale temporary snapshot files.", removedTemporaryFiles);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                // Avoid exception messages/connection strings in public logs.
                logger.LogError("Demo retention cycle failed ({ExceptionType}); next scheduled cycle will retry.", exception.GetType().Name);
            }

            try
            {
                if (!await timer.WaitForNextTickAsync(stoppingToken)) break;
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
        }
    }

    private async Task<int> RunOneBatchAsync(DemoRetentionOptions options, CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<SmartFarmDbContext>();
        await db.Database.OpenConnectionAsync(cancellationToken);
        try
        {
            var connection = db.Database.GetDbConnection();
            if (!DemoRetentionPolicy.IsEligibleRuntime(
                    enabled: true,
                    isProduction: true,
                    databaseName: connection.Database,
                    dataSource: GetDataSource(connection)))
                throw new InvalidOperationException("Database identity is outside the demo retention allowlist.");

            await using (var identityCommand = connection.CreateCommand())
            {
                identityCommand.CommandText = "SET QUOTED_IDENTIFIER ON; SET ANSI_NULLS ON; SET ANSI_PADDING ON; SET ANSI_WARNINGS ON; SET CONCAT_NULL_YIELDS_NULL ON; SET ARITHABORT ON; SET NUMERIC_ROUNDABORT OFF; SELECT DB_NAME();";
                identityCommand.CommandTimeout = 5;
                var actualDatabase = Convert.ToString(await identityCommand.ExecuteScalarAsync(cancellationToken));
                if (!string.Equals(actualDatabase, connection.Database, StringComparison.OrdinalIgnoreCase) ||
                    !DemoRetentionPolicy.IsEligibleDatabase(actualDatabase))
                    throw new InvalidOperationException("Live SQL database identity failed the demo retention guard.");
            }

            var total = 0;
            foreach (var rule in DemoRetentionPolicy.CreateRules(DateTimeOffset.UtcNow, options))
            {
                // Plant Doctor modules are optional on some demo snapshots.
                // A missing table is skipped; a present table with an
                // unexpected schema still fails closed through the DELETE.
                if (!await TableExistsAsync(connection, rule.TableName, cancellationToken))
                    continue;

                await using var command = connection.CreateCommand();
                command.CommandText = DemoRetentionPolicy.BuildDeleteCommand(rule);
                command.CommandTimeout = 10;
                AddParameter(command, "@BatchSize", DbType.Int32, options.BatchSize);
                AddParameter(command, "@Cutoff", DbType.DateTimeOffset, rule.CutoffUtc);
                total += await command.ExecuteNonQueryAsync(cancellationToken);
            }

            return total;
        }
        finally
        {
            await db.Database.CloseConnectionAsync();
        }
    }

    private static int CleanupStaleSnapshotTemps(DemoRetentionOptions options, CameraMonitoringOptions camera)
    {
        var expectedRoot = Path.GetFullPath(Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "SmartFarmMini", "Phase9", "data", "snapshots"));
        if (string.IsNullOrWhiteSpace(camera.SnapshotStoragePath) ||
            !string.Equals(Path.GetFullPath(camera.SnapshotStoragePath), expectedRoot, StringComparison.OrdinalIgnoreCase) ||
            !Directory.Exists(expectedRoot)) return 0;

        var rootInfo = new DirectoryInfo(expectedRoot);
        if ((rootInfo.Attributes & FileAttributes.ReparsePoint) != 0) return 0;

        var cutoffUtc = DateTime.UtcNow.AddHours(-options.TemporarySnapshotHours);
        var removed = 0;
        foreach (var path in Directory.EnumerateFiles(expectedRoot, "*.jpg.tmp", SearchOption.TopDirectoryOnly))
        {
            var name = Path.GetFileName(path);
            var stem = name[..^".jpg.tmp".Length];
            if (!Guid.TryParseExact(stem, "N", out _)) continue;
            var info = new FileInfo(path);
            if ((info.Attributes & FileAttributes.ReparsePoint) != 0 || info.LastWriteTimeUtc >= cutoffUtc) continue;
            info.Delete();
            removed++;
        }
        return removed;
    }

    private static string? GetDataSource(DbConnection connection)
    {
        try
        {
            var builder = new DbConnectionStringBuilder { ConnectionString = connection.ConnectionString };
            if (builder.TryGetValue("Data Source", out var value) || builder.TryGetValue("Server", out value))
                return Convert.ToString(value);
        }
        catch (ArgumentException)
        {
            return null;
        }
        return null;
    }

    private static void AddParameter(DbCommand command, string name, DbType type, object value)
    {
        var parameter = command.CreateParameter();
        parameter.ParameterName = name;
        parameter.DbType = type;
        parameter.Value = value;
        command.Parameters.Add(parameter);
    }

    private static async Task<bool> TableExistsAsync(
        DbConnection connection,
        string tableName,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT CASE WHEN OBJECT_ID(@QualifiedTable, N'U') IS NULL THEN CAST(0 AS bit) ELSE CAST(1 AS bit) END;";
        command.CommandTimeout = 5;
        AddParameter(command, "@QualifiedTable", DbType.String, $"dbo.{tableName}");
        return Convert.ToBoolean(await command.ExecuteScalarAsync(cancellationToken));
    }
}
