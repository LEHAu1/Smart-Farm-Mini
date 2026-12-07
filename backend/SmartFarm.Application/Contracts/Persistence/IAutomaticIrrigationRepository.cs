using SmartFarm.Application.DTOs.Common;
using SmartFarm.Application.Contracts.Services;
using SmartFarm.Domain.Entities;

namespace SmartFarm.Application.Contracts.Persistence;

public sealed record AutomaticIrrigationRuleSnapshot(
    IrrigationRule Rule,
    Device Device,
    SensorReading? SoilMoisture,
    SensorReading? WaterLevel,
    IrrigationLog? ActiveSession,
    DateTimeOffset? LastIrrigationEndedAtUtc);

public interface IAutomaticIrrigationRepository
{
    Task<IReadOnlyList<AutomaticIrrigationRuleSnapshot>> GetEnabledRuleSnapshotsAsync(
        int limit,
        AutomaticIrrigationRuleCursorPosition? after,
        CancellationToken cancellationToken = default);
    Task<bool> TryAddEvaluationAsync(IrrigationEvaluationHistory evaluation, CancellationToken cancellationToken = default);
    Task<PageResult<IrrigationEvaluationHistory>> GetEvaluationsPageAsync(Guid deviceId, int pageNumber, int pageSize, CancellationToken cancellationToken = default);
    Task<int> DeleteEvaluationsBeforeAsync(DateTimeOffset cutoffUtc, CancellationToken cancellationToken = default);
}
