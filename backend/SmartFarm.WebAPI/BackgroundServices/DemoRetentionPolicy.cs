namespace SmartFarm.WebAPI.BackgroundServices;

/// <summary>One statically-defined, parameterized delete rule.</summary>
public sealed record DemoRetentionRule(string TableName, string Predicate, DateTimeOffset CutoffUtc);

/// <summary>
/// Pure policy construction and isolation checks. Identifiers and predicates
/// below are compile-time constants; only cutoff and batch size are parameters.
/// </summary>
public static class DemoRetentionPolicy
{
    private const string LocalDbDataSource = @"(localdb)\MSSQLLocalDB";
    // Retention is currently approved only for the restored, sanitized Phase 10
    // clone. A valid-looking name is not sufficient authorization to delete.
    public const string ApprovedDatabaseName = "SmartFarmMini_Phase9_Demo_9C4F18A2";

    public static bool IsEligibleDatabase(string? databaseName) =>
        string.Equals(databaseName, ApprovedDatabaseName, StringComparison.OrdinalIgnoreCase);

    public static bool IsEligibleLocalDbDataSource(string? dataSource) =>
        string.Equals(dataSource?.Trim(), LocalDbDataSource, StringComparison.OrdinalIgnoreCase);

    public static bool IsEligibleRuntime(bool enabled, bool isProduction, string? databaseName, string? dataSource) =>
        enabled && isProduction && IsEligibleDatabase(databaseName) && IsEligibleLocalDbDataSource(dataSource);

    public static IReadOnlyList<DemoRetentionRule> CreateRules(DateTimeOffset nowUtc, DemoRetentionOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        if (nowUtc.Offset != TimeSpan.Zero)
            throw new ArgumentException("Retention evaluation time must be UTC.", nameof(nowUtc));

        options.Validate();
        return
        [
            new("SensorReadings", "[ReceivedAtUtc] < @Cutoff", nowUtc.AddDays(-options.SensorReadingsDays)),
            new("Alerts", "[IsResolved] = 1 AND [ResolvedAtUtc] IS NOT NULL AND [ResolvedAtUtc] < @Cutoff", nowUtc.AddDays(-options.AlertsDays)),
            new("RefreshTokens", "([RevokedAtUtc] IS NOT NULL AND [RevokedAtUtc] < @Cutoff) OR ([RevokedAtUtc] IS NULL AND [ExpiresAtUtc] < @Cutoff)", nowUtc.AddDays(-options.RefreshTokensDays)),
            new("SystemLogs", "[CreatedAtUtc] < @Cutoff", nowUtc.AddDays(-options.SystemLogsDays)),
            new("IrrigationLogs", "[CompletedAtUtc] IS NOT NULL AND [CompletedAtUtc] < @Cutoff", nowUtc.AddDays(-options.IrrigationHistoryDays)),
            new("IrrigationEvaluationHistory", "[EvaluatedAtUtc] < @Cutoff", nowUtc.AddDays(-options.IrrigationHistoryDays)),
            new("PlantDoctorChatMessages", "[CreatedAtUtc] < @Cutoff", nowUtc.AddDays(-options.PlantDoctorHistoryDays)),
            new("PlantDoctorScans", "[CreatedAtUtc] < @Cutoff", nowUtc.AddDays(-options.PlantDoctorHistoryDays)),
            new("PlantDoctorAlerts", "[ResolvedAtUtc] IS NOT NULL AND [ResolvedAtUtc] < @Cutoff", nowUtc.AddDays(-options.PlantDoctorHistoryDays))
        ];
    }

    private static readonly IReadOnlyDictionary<string, string> AllowedRules = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["SensorReadings"] = "[ReceivedAtUtc] < @Cutoff",
        ["Alerts"] = "[IsResolved] = 1 AND [ResolvedAtUtc] IS NOT NULL AND [ResolvedAtUtc] < @Cutoff",
        ["RefreshTokens"] = "([RevokedAtUtc] IS NOT NULL AND [RevokedAtUtc] < @Cutoff) OR ([RevokedAtUtc] IS NULL AND [ExpiresAtUtc] < @Cutoff)",
        ["SystemLogs"] = "[CreatedAtUtc] < @Cutoff",
        ["IrrigationLogs"] = "[CompletedAtUtc] IS NOT NULL AND [CompletedAtUtc] < @Cutoff",
        ["IrrigationEvaluationHistory"] = "[EvaluatedAtUtc] < @Cutoff",
        ["PlantDoctorChatMessages"] = "[CreatedAtUtc] < @Cutoff",
        ["PlantDoctorScans"] = "[CreatedAtUtc] < @Cutoff",
        ["PlantDoctorAlerts"] = "[ResolvedAtUtc] IS NOT NULL AND [ResolvedAtUtc] < @Cutoff"
    };

    public static string BuildDeleteCommand(DemoRetentionRule rule)
    {
        ArgumentNullException.ThrowIfNull(rule);
        if (!AllowedRules.TryGetValue(rule.TableName, out var predicate))
            throw new InvalidOperationException("Retention rule table is not allowlisted.");

        if (rule.CutoffUtc.Offset != TimeSpan.Zero)
            throw new InvalidOperationException("Retention cutoff must use UTC.");

        // Never interpolate a caller-supplied predicate; use the canonical
        // compile-time predicate for the allowlisted table.
        return $"DELETE TOP (@BatchSize) FROM [dbo].[{rule.TableName}] WHERE {predicate};";
    }
}
