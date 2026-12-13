using Microsoft.EntityFrameworkCore;
using System.Data;
using SmartFarm.Application.PlantDoctor;
using SmartFarm.Domain.Entities;
using SmartFarm.Infrastructure.Persistence.Data;

namespace SmartFarm.Infrastructure.PlantDoctor;

public sealed class PlantDoctorRepository(SmartFarmDbContext db) : IPlantDoctorRepository
{
    public Task<bool> IsOwnedActiveDeviceAsync(Guid deviceId, Guid ownerId, CancellationToken ct) =>
        db.Devices.AnyAsync(d => d.Id == deviceId && d.OwnerId == ownerId && d.IsActive && !d.IsDeleted, ct);
    public async Task<bool> TryAddProfileWithinQuotaAsync(PlantProfile profile, int maximumActiveProfiles, CancellationToken ct)
    {
        if (maximumActiveProfiles < 1) throw new ArgumentOutOfRangeException(nameof(maximumActiveProfiles));
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        var resource = $"PlantProfileQuota:{profile.OwnerId:D}";
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            DECLARE @lockResult int;
            EXEC @lockResult = sys.sp_getapplock @Resource={resource}, @LockMode=N'Exclusive', @LockOwner=N'Transaction', @LockTimeout=5000;
            IF @lockResult < 0 THROW 51000, 'Plant profile quota lock unavailable.', 1;
            """, ct);
        var count = await db.PlantProfiles.CountAsync(p => p.OwnerId == profile.OwnerId && !p.IsDeleted, ct);
        if (count >= maximumActiveProfiles)
        {
            await transaction.RollbackAsync(ct);
            return false;
        }
        await db.PlantProfiles.AddAsync(profile, ct);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return true;
    }
    public Task<PlantProfile?> GetProfileAsync(Guid id, Guid ownerId, CancellationToken ct) =>
        db.PlantProfiles.FirstOrDefaultAsync(p => p.Id == id && p.OwnerId == ownerId, ct);
    public async Task<IReadOnlyList<PlantProfile>> GetProfilesAsync(Guid ownerId, CancellationToken ct) =>
        await db.PlantProfiles.AsNoTracking().Where(p => p.OwnerId == ownerId).OrderBy(p => p.Name).ThenBy(p => p.Id).ToListAsync(ct);
    public Task SaveProfileAsync(PlantProfile profile, CancellationToken ct) => db.SaveChangesAsync(ct);
    public async Task<IReadOnlyList<SensorReading>> GetRecentReadingsAsync(Guid deviceId, DateTimeOffset sinceUtc, int take, CancellationToken ct) =>
        await db.SensorReadings.AsNoTracking().Where(x => x.DeviceId == deviceId && x.RecordedAtUtc >= sinceUtc)
            .OrderByDescending(x => x.RecordedAtUtc).ThenByDescending(x => x.Id).Take(Math.Clamp(take, 1, 500)).ToListAsync(ct);
    public async Task<IReadOnlyList<PlantDoctorScan>> GetRecentScansAsync(Guid profileId, Guid ownerId, int take, CancellationToken ct) =>
        await db.PlantDoctorScans.AsNoTracking().Where(x => x.ProfileId == profileId && x.OwnerId == ownerId)
            .OrderByDescending(x => x.CreatedAtUtc).ThenByDescending(x => x.Id).Take(Math.Clamp(take, 1, 20)).ToListAsync(ct);
    public async Task AddScanAsync(PlantDoctorScan scan, CancellationToken ct) { await db.PlantDoctorScans.AddAsync(scan, ct); await db.SaveChangesAsync(ct); }
    public async Task<IReadOnlyList<PlantDoctorAlert>> GetAlertsAsync(Guid profileId, Guid ownerId, int take, CancellationToken ct) =>
        await db.PlantDoctorAlerts.AsNoTracking().Where(x => x.ProfileId == profileId && x.OwnerId == ownerId)
            .OrderByDescending(x => x.ObservedAtUtc).ThenByDescending(x => x.Id).Take(Math.Clamp(take, 1, 100)).ToListAsync(ct);
    public async Task<IReadOnlyList<PlantDoctorAlert>> GetActiveAlertsAsync(Guid profileId, Guid ownerId, CancellationToken ct) =>
        await db.PlantDoctorAlerts.Where(x => x.ProfileId == profileId && x.OwnerId == ownerId && x.ResolvedAtUtc == null).ToListAsync(ct);
    public async Task AddAlertsAsync(IReadOnlyList<PlantDoctorAlert> alerts, CancellationToken ct)
    {
        if (alerts.Count == 0) return;
        await db.PlantDoctorAlerts.AddRangeAsync(alerts, ct); await db.SaveChangesAsync(ct);
    }
    public Task<PlantDoctorAlert?> GetAlertAsync(Guid id, Guid ownerId, CancellationToken ct) =>
        db.PlantDoctorAlerts.FirstOrDefaultAsync(x => x.Id == id && x.OwnerId == ownerId, ct);
    public Task SaveAlertAsync(PlantDoctorAlert alert, CancellationToken ct) => db.SaveChangesAsync(ct);
    public async Task<IReadOnlyList<PlantDoctorChatMessage>> GetChatAsync(Guid profileId, Guid ownerId, int take, CancellationToken ct) =>
        await db.PlantDoctorChatMessages.AsNoTracking().Where(x => x.ProfileId == profileId && x.OwnerId == ownerId)
            .OrderByDescending(x => x.CreatedAtUtc).ThenByDescending(x => x.Id).Take(Math.Clamp(take, 1, 40)).ToListAsync(ct);
    public async Task AddChatMessagesAsync(PlantDoctorChatMessage user, PlantDoctorChatMessage assistant, CancellationToken ct)
    {
        await db.PlantDoctorChatMessages.AddRangeAsync(user, assistant); await db.SaveChangesAsync(ct);
    }
}
