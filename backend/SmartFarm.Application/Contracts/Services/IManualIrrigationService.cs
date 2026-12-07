using SmartFarm.Application.DTOs.Irrigation;

namespace SmartFarm.Application.Contracts.Services;

public interface IManualIrrigationService
{
    Task<ManualIrrigationOperationDto> StartAsync(Guid ownerId, Guid deviceId, StartManualIrrigationRequest request, CancellationToken cancellationToken = default);
    Task<ManualIrrigationOperationDto> StopAsync(Guid ownerId, Guid deviceId, Guid sessionId, StopManualIrrigationRequest request, CancellationToken cancellationToken = default);
}
