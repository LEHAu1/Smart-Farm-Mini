using Microsoft.EntityFrameworkCore;
using SmartFarm.Infrastructure.Persistence.Data;

namespace SmartFarm.WebAPI.BackgroundServices;

public static class TelemetryWorkerSchemaRequirements
{
    public static readonly string[] ThroughDeviceCommandLeases =
    [
        "20261105051702_InitialCreate_v2",
        "20261113150000_SensorReadingCompatibilityFix",
        "20261122120000_AddGoogleAuthColumns",
        "20261124120256_CanonicalSchemaAlignment",
        "20261124120435_IdentityKeyAndSoftDeleteIndex",
        "20261124121439_RefreshTokenExpiryInvariant",
        "20261125012849_AddDeviceCommandDispatchLeases"
    ];

    public static IReadOnlyList<string> For(string workerName) => workerName switch
    {
        TelemetryWorkerRuntimeState.AggregationWorker => ThroughDeviceCommandLeases,
        TelemetryWorkerRuntimeState.AlertWorker => ThroughDeviceCommandLeases
            .Append("20261204120000_AddTelemetryAlertResolutionAndActiveIndex")
            .ToArray(),
        _ => throw new ArgumentOutOfRangeException(nameof(workerName), workerName, "Unknown telemetry worker.")
    };
}

public sealed record TelemetryWorkerSchemaCheck(
    bool IsCompatible,
    IReadOnlyList<string> MissingMigrations,
    IReadOnlyList<string> MissingSchemaRequirements);

public interface ITelemetryWorkerSchemaGuard
{
    Task<TelemetryWorkerSchemaCheck> CheckAsync(string workerName, CancellationToken cancellationToken);
}

/// <summary>Read-only migration-history and physical-schema check before worker repositories are resolved.</summary>
public sealed class TelemetryWorkerSchemaGuard(SmartFarmDbContext dbContext) : ITelemetryWorkerSchemaGuard
{
    public async Task<TelemetryWorkerSchemaCheck> CheckAsync(string workerName, CancellationToken cancellationToken)
    {
        var applied = (await dbContext.Database.GetAppliedMigrationsAsync(cancellationToken))
            .ToHashSet(StringComparer.Ordinal);
        var missing = TelemetryWorkerSchemaRequirements.For(workerName)
            .Where(migrationId => !applied.Contains(migrationId))
            .ToArray();
        if (missing.Length > 0)
            return new TelemetryWorkerSchemaCheck(false, missing, Array.Empty<string>());

        var schema = await CheckPhysicalSchemaAsync(workerName, cancellationToken);
        return new TelemetryWorkerSchemaCheck(schema.Count == 0, Array.Empty<string>(), schema);
    }

    private async Task<IReadOnlyList<string>> CheckPhysicalSchemaAsync(
        string workerName,
        CancellationToken cancellationToken)
    {
        var checks = workerName switch
        {
            TelemetryWorkerRuntimeState.AggregationWorker => AggregationSchemaChecks,
            TelemetryWorkerRuntimeState.AlertWorker => AlertSchemaChecks,
            _ => throw new ArgumentOutOfRangeException(nameof(workerName), workerName, "Unknown telemetry worker.")
        };

        var connection = dbContext.Database.GetDbConnection();
        var shouldClose = connection.State != System.Data.ConnectionState.Open;
        if (shouldClose)
            await connection.OpenAsync(cancellationToken);

        try
        {
            var missing = new List<string>();
            foreach (var check in checks)
            {
                await using var command = connection.CreateCommand();
                command.CommandText = check.Sql;
                var result = await command.ExecuteScalarAsync(cancellationToken);
                if (result is null || !Convert.ToBoolean(result, System.Globalization.CultureInfo.InvariantCulture))
                    missing.Add(check.Name);
            }

            return missing;
        }
        finally
        {
            if (shouldClose)
                await connection.CloseAsync();
        }
    }

    private sealed record SchemaCheck(string Name, string Sql);

    private static readonly SchemaCheck[] AggregationSchemaChecks =
    [
        new("dbo.SensorReadings required columns", TableAndColumns("SensorReadings", "DeviceId", "SensorType", "RecordedAtUtc", "Value", "Unit")),
        new("dbo.SensorReadingAggregates required columns", TableAndColumns("SensorReadingAggregates", "Id", "DeviceId", "SensorType", "HourBucket", "AvgValue", "MinValue", "MaxValue", "SampleCount", "Unit", "AggregatedAtUtc")),
        new("IX_SensorAgg_Device_Type_Hour unique key", UniqueIndex("SensorReadingAggregates", "IX_SensorAgg_Device_Type_Hour", ["DeviceId", "SensorType", "HourBucket"], requireFilter: false))
    ];

    private static readonly SchemaCheck[] AlertSchemaChecks =
    [
        new("dbo.Devices required columns", TableAndColumns("Devices", "Id", "IsActive", "IsDeleted", "IsOnline", "LastSeenAtUtc", "CreatedAtUtc")),
        new("dbo.SensorReadings required columns", TableAndColumns("SensorReadings", "DeviceId", "SensorType", "RecordedAtUtc", "Value")),
        new("dbo.Alerts required columns", TableAndColumns("Alerts", "Id", "DeviceId", "AlertCode", "Title", "Message", "Severity", "IsResolved", "CreatedAtUtc", "ResolvedAtUtc", "ResolutionType", "ConditionRecoveredAtUtc")),
        new("UX_Alerts_Active_DeviceId_AlertCode filtered unique key", UniqueIndex("Alerts", "UX_Alerts_Active_DeviceId_AlertCode", ["DeviceId", "AlertCode"], requireFilter: true))
    ];

    private static string TableAndColumns(string table, params string[] columns)
    {
        var tableName = $"dbo.{table}";
        var checks = string.Join(" AND ", columns.Select(column =>
            $"COL_LENGTH(N'{tableName}', N'{column}') IS NOT NULL"));
        return $"SELECT CONVERT(bit, CASE WHEN OBJECT_ID(N'{tableName}', N'U') IS NOT NULL AND {checks} THEN 1 ELSE 0 END);";
    }

    private static string UniqueIndex(string table, string indexName, string[] keyColumns, bool requireFilter)
    {
        var tableName = $"dbo.{table}";
        var objectId = $"OBJECT_ID(N'{tableName}', N'U')";
        var keyCount = keyColumns.Length;
        var keyChecks = string.Join(" AND ", keyColumns.Select((column, index) =>
            $"EXISTS (SELECT 1 FROM sys.index_columns ic JOIN sys.columns c ON c.object_id = ic.object_id AND c.column_id = ic.column_id WHERE ic.object_id = i.object_id AND ic.index_id = i.index_id AND ic.key_ordinal = {index + 1} AND c.name = N'{column}')"));
        var filterCheck = requireFilter
            ? "AND i.has_filter = 1 AND LOWER(REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(i.filter_definition, N'[', N''), N']', N''), N' ', N''), CHAR(9), N''), CHAR(10), N''), CHAR(13), N''), N'(', N''), N')', N'')) = N'isresolved=0'"
            : "AND i.has_filter = 0";

        return $@"SELECT CONVERT(bit, CASE WHEN EXISTS (
    SELECT 1 FROM sys.indexes i
    WHERE i.object_id = {objectId}
      AND i.name = N'{indexName}'
      AND i.is_unique = 1
      {filterCheck}
      AND (SELECT COUNT(*) FROM sys.index_columns ic WHERE ic.object_id = i.object_id AND ic.index_id = i.index_id AND ic.key_ordinal > 0) = {keyCount}
      AND {keyChecks}
) THEN 1 ELSE 0 END);";
    }
}

/// <summary>Sanitized runtime status surfaced by /health/ready.</summary>
public sealed class TelemetryWorkerRuntimeState
{
    public const string AlertWorker = "AlertEngine";
    public const string AggregationWorker = "SensorAggregation";

    private string _alertStatus = "Starting";
    private string _aggregationStatus = "Starting";

    public string AlertStatus => Volatile.Read(ref _alertStatus);
    public string AggregationStatus => Volatile.Read(ref _aggregationStatus);

    public void SetStatus(string workerName, string status)
    {
        switch (workerName)
        {
            case AlertWorker:
                Volatile.Write(ref _alertStatus, status);
                break;
            case AggregationWorker:
                Volatile.Write(ref _aggregationStatus, status);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(workerName), workerName, "Unknown telemetry worker.");
        }
    }
}
