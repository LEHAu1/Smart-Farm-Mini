using SmartFarm.Application.DTOs.DeviceCommand;
using SmartFarm.Application.DTOs.Common;
using SmartFarm.Domain.Enums;

namespace SmartFarm.Application.Contracts.Services
{
    /// <summary>
    /// Giao diện dịch vụ nghiệp vụ lệnh điều khiển thiết bị (DeviceCommand Service)
    /// </summary>
    public interface IDeviceCommandService
    {
        Task<PageResult<DeviceCommandDto>> GetPagedAsync(Guid? ownerId, Guid? deviceId, CommandStatus? status, PaginationParams pagination, CancellationToken cancellationToken = default);
        Task<DeviceCommandDto> CreateCommandAsync(CreateDeviceCommandRequest request, CancellationToken cancellationToken = default);
        Task<DeviceCommandDto?> GetByIdAsync(Guid commandId, CancellationToken cancellationToken = default);
        Task<IReadOnlyList<DeviceCommandDto>> GetPendingCommandsAsync(Guid deviceId, CancellationToken cancellationToken = default);
        Task<bool> TryAcquireDispatchLeaseAsync(
            Guid commandId,
            Guid leaseOwnerId,
            DateTimeOffset nowUtc,
            DateTimeOffset leaseUntilUtc,
            DateTimeOffset deviceLastSeenCutoffUtc,
            int maxAttempts,
            CancellationToken cancellationToken = default);
        Task<bool> ReleaseDispatchLeaseAsync(Guid commandId, Guid leaseOwnerId, CancellationToken cancellationToken = default);
        Task<IReadOnlyList<DeviceCommandDto>> GetRecentCommandsAsync(Guid deviceId, int limit = 20, CancellationToken cancellationToken = default);
        Task<DeviceCommandDto> AcknowledgeCommandAsync(Guid commandId, CancellationToken cancellationToken = default);
        Task<DeviceCommandDto> AcknowledgeCommandAtAsync(Guid commandId, DateTimeOffset acknowledgedAtUtc, CancellationToken cancellationToken = default);
        Task<DeviceCommandDto> AcknowledgeAndCompleteCommandAsync(Guid commandId, DateTimeOffset acknowledgedAtUtc, CancellationToken cancellationToken = default);
        Task<DeviceCommandDto> CompleteCommandAsync(Guid commandId, CancellationToken cancellationToken = default);
        Task<DeviceCommandDto> FailCommandAsync(Guid commandId, string errorMessage, CancellationToken cancellationToken = default);
    }
}

