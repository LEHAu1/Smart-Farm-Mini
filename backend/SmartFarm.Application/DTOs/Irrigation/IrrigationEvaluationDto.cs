namespace SmartFarm.Application.DTOs.Irrigation;

public sealed record IrrigationEvaluationDto(
    Guid Id,
    Guid RuleId,
    Guid DeviceId,
    DateTimeOffset EvaluatedAtUtc,
    string Decision,
    IReadOnlyList<string> ReasonCodes,
    bool IsDryRun,
    decimal? SoilMoisture,
    DateTimeOffset? SoilMoistureAtUtc,
    decimal? WaterLevel,
    DateTimeOffset? WaterLevelAtUtc,
    bool CommandCreated);
