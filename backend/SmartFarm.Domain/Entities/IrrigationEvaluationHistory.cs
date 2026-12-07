using System.Text.Json;

namespace SmartFarm.Domain.Entities;

/// <summary>Persisted explanation of a single automatic-irrigation dry-run decision.</summary>
public sealed class IrrigationEvaluationHistory
{
    public Guid Id { get; private set; }
    public Guid RuleId { get; private set; }
    public Guid DeviceId { get; private set; }
    public DateTimeOffset EvaluatedAtUtc { get; private set; }
    public DateTimeOffset BucketStartUtc { get; private set; }
    public string Decision { get; private set; } = string.Empty;
    public string ReasonCodesJson { get; private set; } = "[]";
    public decimal? SoilMoisture { get; private set; }
    public DateTimeOffset? SoilMoistureAtUtc { get; private set; }
    public decimal? WaterLevel { get; private set; }
    public DateTimeOffset? WaterLevelAtUtc { get; private set; }
    public bool IsDryRun { get; private set; }
    public bool CommandCreated { get; private set; }

    private IrrigationEvaluationHistory() { }

    public IrrigationEvaluationHistory(
        Guid ruleId,
        Guid deviceId,
        DateTimeOffset evaluatedAtUtc,
        DateTimeOffset bucketStartUtc,
        string decision,
        IReadOnlyCollection<string> reasonCodes,
        decimal? soilMoisture,
        DateTimeOffset? soilMoistureAtUtc,
        decimal? waterLevel,
        DateTimeOffset? waterLevelAtUtc)
    {
        if (ruleId == Guid.Empty) throw new ArgumentException("Rule ID is required.", nameof(ruleId));
        if (deviceId == Guid.Empty) throw new ArgumentException("Device ID is required.", nameof(deviceId));
        ValidateUtc(evaluatedAtUtc, nameof(evaluatedAtUtc));
        ValidateUtc(bucketStartUtc, nameof(bucketStartUtc));
        if (bucketStartUtc > evaluatedAtUtc) throw new ArgumentException("History bucket cannot be later than evaluation time.", nameof(bucketStartUtc));
        if (decision is not ("Disabled" or "Blocked" or "WouldStart" or "WouldStop" or "NoAction"))
            throw new ArgumentOutOfRangeException(nameof(decision));
        if (reasonCodes is null || reasonCodes.Count == 0 || reasonCodes.Any(string.IsNullOrWhiteSpace))
            throw new ArgumentException("At least one reason code is required.", nameof(reasonCodes));
        ValidateReading(soilMoisture, soilMoistureAtUtc, nameof(soilMoisture));
        ValidateReading(waterLevel, waterLevelAtUtc, nameof(waterLevel));

        Id = Guid.NewGuid();
        RuleId = ruleId;
        DeviceId = deviceId;
        EvaluatedAtUtc = evaluatedAtUtc;
        BucketStartUtc = bucketStartUtc;
        Decision = decision;
        ReasonCodesJson = JsonSerializer.Serialize(reasonCodes);
        SoilMoisture = soilMoisture;
        SoilMoistureAtUtc = soilMoistureAtUtc;
        WaterLevel = waterLevel;
        WaterLevelAtUtc = waterLevelAtUtc;
        IsDryRun = true;
        CommandCreated = false;
    }

    private static void ValidateReading(decimal? value, DateTimeOffset? timestamp, string name)
    {
        if (value.HasValue != timestamp.HasValue) throw new ArgumentException("Sensor value and timestamp must be supplied together.", name);
        if (timestamp.HasValue) ValidateUtc(timestamp.Value, name);
    }

    private static void ValidateUtc(DateTimeOffset value, string name)
    {
        if (value.Offset != TimeSpan.Zero) throw new ArgumentException("Timestamp must be UTC.", name);
    }
}
