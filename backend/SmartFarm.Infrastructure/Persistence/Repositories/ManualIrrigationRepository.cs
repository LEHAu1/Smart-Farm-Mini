using Microsoft.EntityFrameworkCore;
using Microsoft.Data.SqlClient;
using SmartFarm.Application.Contracts.Persistence;
using SmartFarm.Application.DTOs.Irrigation;
using SmartFarm.Domain.Entities;
using SmartFarm.Domain.Enums;
using SmartFarm.Infrastructure.Persistence.Data;

namespace SmartFarm.Infrastructure.Persistence.Repositories;

public sealed class ManualIrrigationRepository(SmartFarmDbContext context) : IManualIrrigationRepository
{
    public Task<Device?> GetOwnedDeviceAsync(Guid deviceId, Guid ownerId, CancellationToken cancellationToken = default) =>
        context.Devices.FirstOrDefaultAsync(d => d.Id == deviceId && d.OwnerId == ownerId && !d.IsDeleted, cancellationToken);

    public Task<DeviceCommand?> GetByIdempotencyKeyAsync(Guid deviceId, string idempotencyKey, CancellationToken cancellationToken = default) =>
        context.DeviceCommands.FirstOrDefaultAsync(c => c.DeviceId == deviceId && c.IdempotencyKey == idempotencyKey, cancellationToken);

    public Task<DeviceCommand?> GetSessionCommandAsync(Guid sessionId, string action, CancellationToken cancellationToken = default) =>
        context.DeviceCommands.Where(c => c.IrrigationLogId == sessionId && c.Action == action)
            .OrderByDescending(c => c.CreatedAtUtc).FirstOrDefaultAsync(cancellationToken);

    public Task<IrrigationLog?> GetCurrentSessionAsync(Guid deviceId, CancellationToken cancellationToken = default) =>
        context.IrrigationLogs.FirstOrDefaultAsync(l => l.DeviceId == deviceId &&
            (l.Status == IrrigationStatus.InProgress || l.Status == IrrigationStatus.StartPending || l.Status == IrrigationStatus.StopPending), cancellationToken);

    public Task<IrrigationLog?> GetSessionAsync(Guid sessionId, Guid deviceId, CancellationToken cancellationToken = default) =>
        context.IrrigationLogs.FirstOrDefaultAsync(l => l.Id == sessionId && l.DeviceId == deviceId, cancellationToken);

    public async Task CreateStartAsync(DeviceCommand command, IrrigationLog session, CancellationToken cancellationToken = default)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, cancellationToken);
        await context.IrrigationLogs.AddAsync(session, cancellationToken);
        await context.DeviceCommands.AddAsync(command, cancellationToken);
        try
        {
            await context.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.GetBaseException() is SqlException { Number: 2601 or 2627 })
        {
            await transaction.RollbackAsync(cancellationToken);
            throw new ManualIrrigationConcurrencyException("A device already has an active irrigation session or this idempotency key was used.", ex);
        }
    }

    public async Task CreateStopAsync(DeviceCommand command, IrrigationLog session, CancellationToken cancellationToken = default)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, cancellationToken);
        context.IrrigationLogs.Update(session);
        await context.DeviceCommands.AddAsync(command, cancellationToken);
        try
        {
            await context.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.GetBaseException() is SqlException { Number: 2601 or 2627 })
        {
            await transaction.RollbackAsync(cancellationToken);
            throw new ManualIrrigationConcurrencyException("A stop request or active session was created concurrently.", ex);
        }
    }

    public async Task SaveLifecycleAsync(DeviceCommand command, IrrigationLog session, CancellationToken cancellationToken = default)
    {
        context.DeviceCommands.Update(command);
        context.IrrigationLogs.Update(session);
        await context.SaveChangesAsync(cancellationToken);
    }
}
