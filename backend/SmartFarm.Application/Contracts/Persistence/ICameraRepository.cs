using SmartFarm.Domain.Entities;

namespace SmartFarm.Application.Contracts.Persistence;

public interface ICameraRepository
{
    Task<(IReadOnlyList<Camera> Items, int TotalCount)> GetPagedAsync(Guid ownerId, int pageNumber, int pageSize, CancellationToken cancellationToken = default);
    Task<Camera?> GetOwnedAsync(Guid id, Guid ownerId, CancellationToken cancellationToken = default);
    Task<bool> AddIfDeviceOwnedAsync(Camera camera, CancellationToken cancellationToken = default);
    Task<bool> SaveIfDeviceOwnedAsync(Camera camera, CancellationToken cancellationToken = default);
    Task<(IReadOnlyList<CameraSnapshot> Items, int TotalCount)> GetSnapshotsAsync(Guid cameraId, int pageNumber, int pageSize, CancellationToken cancellationToken = default);
    Task<CameraSnapshot?> GetSnapshotAsync(Guid cameraId, Guid snapshotId, CancellationToken cancellationToken = default);
    Task AddSnapshotAsync(CameraSnapshot snapshot, CancellationToken cancellationToken = default);
    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}
