using Microsoft.EntityFrameworkCore;
using SmartFarm.Application.Contracts.Persistence;
using SmartFarm.Domain.Entities;
using SmartFarm.Infrastructure.Persistence.Data;

namespace SmartFarm.Infrastructure.Persistence.Repositories;

public sealed class CameraRepository(SmartFarmDbContext context) : ICameraRepository
{
    public async Task<(IReadOnlyList<Camera> Items, int TotalCount)> GetPagedAsync(Guid ownerId, int pageNumber, int pageSize, CancellationToken cancellationToken = default)
    {
        var query = context.Cameras.AsNoTracking().Where(x => x.OwnerId == ownerId);
        var total = await query.CountAsync(cancellationToken);
        var items = await query.OrderByDescending(x => x.CreatedAtUtc).ThenByDescending(x => x.Id)
            .Skip((pageNumber - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);
        return (items, total);
    }

    public Task<Camera?> GetOwnedAsync(Guid id, Guid ownerId, CancellationToken cancellationToken = default) =>
        context.Cameras.FirstOrDefaultAsync(x => x.Id == id && x.OwnerId == ownerId, cancellationToken);

    public async Task<bool> AddIfDeviceOwnedAsync(Camera camera, CancellationToken cancellationToken = default)
    {
        await using var tx = await context.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, cancellationToken);
        if (camera.AssociatedDeviceId.HasValue && !await context.Devices.AnyAsync(
                x => x.Id == camera.AssociatedDeviceId.Value && x.OwnerId == camera.OwnerId && x.IsActive && !x.IsDeleted, cancellationToken))
        {
            await tx.RollbackAsync(cancellationToken);
            return false;
        }
        await context.Cameras.AddAsync(camera, cancellationToken);
        await context.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);
        return true;
    }

    public async Task<bool> SaveIfDeviceOwnedAsync(Camera camera, CancellationToken cancellationToken = default)
    {
        await using var tx = await context.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, cancellationToken);
        if (camera.AssociatedDeviceId.HasValue && !await context.Devices.AnyAsync(
                x => x.Id == camera.AssociatedDeviceId.Value && x.OwnerId == camera.OwnerId && x.IsActive && !x.IsDeleted, cancellationToken))
        {
            await tx.RollbackAsync(cancellationToken);
            return false;
        }
        await context.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);
        return true;
    }

    public Task AddAsync(Camera camera, CancellationToken cancellationToken = default) => context.Cameras.AddAsync(camera, cancellationToken).AsTask();

    public async Task<(IReadOnlyList<CameraSnapshot> Items, int TotalCount)> GetSnapshotsAsync(Guid cameraId, int pageNumber, int pageSize, CancellationToken cancellationToken = default)
    {
        var query = context.CameraSnapshots.AsNoTracking().Where(x => x.CameraId == cameraId);
        var total = await query.CountAsync(cancellationToken);
        var items = await query.OrderByDescending(x => x.CreatedAtUtc).ThenByDescending(x => x.Id)
            .Skip((pageNumber - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);
        return (items, total);
    }

    public Task<CameraSnapshot?> GetSnapshotAsync(Guid cameraId, Guid snapshotId, CancellationToken cancellationToken = default) =>
        context.CameraSnapshots.AsNoTracking().FirstOrDefaultAsync(x => x.CameraId == cameraId && x.Id == snapshotId, cancellationToken);

    public Task AddSnapshotAsync(CameraSnapshot snapshot, CancellationToken cancellationToken = default) => context.CameraSnapshots.AddAsync(snapshot, cancellationToken).AsTask();
    public Task SaveChangesAsync(CancellationToken cancellationToken = default) => context.SaveChangesAsync(cancellationToken);
}
