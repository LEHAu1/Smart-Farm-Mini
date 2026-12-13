using SmartFarm.Domain.Entities;

namespace SmartFarm.Application.Contracts.Persistence;

public interface IManualIrrigationRepository
{
    Task<Device?> GetOwnedDeviceAsync(Guid deviceId, Guid ownerId, CancellationToken cancellationToken = default);
    Task<DeviceCommand?> GetByIdempotencyKeyAsync(Guid deviceId, string idempotencyKey, CancellationToken cancellationToken = default);
    Task<DeviceCommand?> GetSessionCommandAsync(Guid sessionId, string action, CancellationToken cancellationToken = default);
    Task<IrrigationLog?> GetCurrentSessionAsync(Guid deviceId, CancellationToken cancellationToken = default);
    Task<IrrigationLog?> GetSessionAsync(Guid sessionId, Guid deviceId, CancellationToken cancellationToken = default);
    Task CreateStartAsync(DeviceCommand command, IrrigationLog session, CancellationToken cancellationToken = default);
    Task CreateStopAsync(DeviceCommand command, IrrigationLog session, CancellationToken cancellationToken = default);
    Task SaveLifecycleAsync(DeviceCommand command, IrrigationLog session, CancellationToken cancellationToken = default);
}
