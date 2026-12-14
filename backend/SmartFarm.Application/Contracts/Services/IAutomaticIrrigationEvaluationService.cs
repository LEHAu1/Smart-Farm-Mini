using SmartFarm.Application.DTOs.Common;
using SmartFarm.Application.DTOs.Irrigation;

namespace SmartFarm.Application.Contracts.Services;

public interface IAutomaticIrrigationEvaluationService
{
    Task<int> EvaluateBatchAsync(CancellationToken cancellationToken = default);
    Task<PageResult<IrrigationEvaluationDto>> GetHistoryPageAsync(Guid deviceId, int pageNumber, int pageSize, CancellationToken cancellationToken = default);
    Task<int> PurgeExpiredHistoryAsync(CancellationToken cancellationToken = default);
}
