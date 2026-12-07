using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using SmartFarm.Application.Contracts.Persistence;
using SmartFarm.Application.Contracts.Services;
using SmartFarm.Application.DTOs.Common;
using SmartFarm.Domain.Entities;
using SmartFarm.Domain.Enums;
using SmartFarm.Infrastructure.Persistence.Data;

namespace SmartFarm.Infrastructure.Persistence.Repositories;

public sealed class AutomaticIrrigationRepository : IAutomaticIrrigationRepository
{
    private readonly SmartFarmDbContext _context;

    public AutomaticIrrigationRepository(SmartFarmDbContext context) => _context = context;

    public async Task<IReadOnlyList<AutomaticIrrigationRuleSnapshot>> GetEnabledRuleSnapshotsAsync(
        int limit,
        AutomaticIrrigationRuleCursorPosition? after,
        CancellationToken cancellationToken = default)
    {
        limit = Math.Clamp(limit, 1, 100);
        var enabledRules = _context.IrrigationRules.AsNoTracking().Where(rule => rule.IsEnabled);
        List<IrrigationRule> rules;
        if (after is null)
        {
            rules = await enabledRules.OrderBy(rule => rule.UpdatedAtUtc).ThenBy(rule => rule.Id)
                .Take(limit).ToListAsync(cancellationToken);
        }
        else
        {
            var following = await enabledRules
                .Where(rule => rule.UpdatedAtUtc > after.UpdatedAtUtc ||
                    (rule.UpdatedAtUtc == after.UpdatedAtUtc && rule.Id.CompareTo(after.RuleId) > 0))
                .OrderBy(rule => rule.UpdatedAtUtc).ThenBy(rule => rule.Id)
                .Take(limit).ToListAsync(cancellationToken);
            rules = following;

            // Wrap to the beginning so a stable bounded batch eventually visits every enabled rule.
            if (rules.Count < limit)
            {
                var beforeOrAtCursor = await enabledRules
                    .Where(rule => rule.UpdatedAtUtc < after.UpdatedAtUtc ||
                        (rule.UpdatedAtUtc == after.UpdatedAtUtc && rule.Id.CompareTo(after.RuleId) <= 0))
                    .OrderBy(rule => rule.UpdatedAtUtc).ThenBy(rule => rule.Id)
                    .Take(limit - rules.Count).ToListAsync(cancellationToken);
                rules.AddRange(beforeOrAtCursor);
            }
        }
        if (rules.Count == 0) return [];

        var deviceIds = rules.Select(rule => rule.DeviceId).Distinct().ToArray();
        var devices = await _context.Devices.AsNoTracking().Where(device => deviceIds.Contains(device.Id))
            .ToDictionaryAsync(device => device.Id, cancellationToken);
        var readings = await _context.SensorReadings.AsNoTracking()
            .Where(reading => deviceIds.Contains(reading.DeviceId) &&
                (reading.SensorType == SensorType.SoilMoisture || reading.SensorType == SensorType.WaterLevel))
            .GroupBy(reading => new { reading.DeviceId, reading.SensorType })
            .Select(group => group.OrderByDescending(reading => reading.RecordedAtUtc)
                .ThenByDescending(reading => reading.ReceivedAtUtc).First())
            .ToListAsync(cancellationToken);
        var readingLookup = readings.ToDictionary(reading => (reading.DeviceId, reading.SensorType));

        var activeStatuses = new[] { IrrigationStatus.InProgress, IrrigationStatus.StartPending, IrrigationStatus.StopPending };
        var activeSessions = await _context.IrrigationLogs.AsNoTracking()
            .Where(log => deviceIds.Contains(log.DeviceId) && activeStatuses.Contains(log.Status))
            .OrderByDescending(log => log.StartedAtUtc)
            .ToListAsync(cancellationToken);
        var activeByDevice = activeSessions.GroupBy(log => log.DeviceId).ToDictionary(group => group.Key, group => group.First());

        var endedAfterUtc = DateTimeOffset.UtcNow.AddDays(-1);
        var endedByDevice = await _context.IrrigationLogs.AsNoTracking()
            .Where(log => deviceIds.Contains(log.DeviceId) && log.CompletedAtUtc != null && log.CompletedAtUtc >= endedAfterUtc)
            .GroupBy(log => log.DeviceId)
            .Select(group => new { DeviceId = group.Key, LastEndedAtUtc = group.Max(log => log.CompletedAtUtc) })
            .ToDictionaryAsync(group => group.DeviceId, group => group.LastEndedAtUtc, cancellationToken);

        var snapshots = new List<AutomaticIrrigationRuleSnapshot>(rules.Count);
        foreach (var rule in rules)
        {
            if (!devices.TryGetValue(rule.DeviceId, out var device)) continue;
            readingLookup.TryGetValue((rule.DeviceId, SensorType.SoilMoisture), out var soil);
            readingLookup.TryGetValue((rule.DeviceId, SensorType.WaterLevel), out var water);
            activeByDevice.TryGetValue(rule.DeviceId, out var active);
            endedByDevice.TryGetValue(rule.DeviceId, out var endedAt);
            snapshots.Add(new(rule, device, soil, water, active, endedAt));
        }
        return snapshots;
    }

    public async Task<bool> TryAddEvaluationAsync(IrrigationEvaluationHistory evaluation, CancellationToken cancellationToken = default)
    {
        var exists = await _context.IrrigationEvaluationHistory.AnyAsync(
            item => item.RuleId == evaluation.RuleId && item.BucketStartUtc == evaluation.BucketStartUtc,
            cancellationToken);
        if (exists) return false;

        await _context.IrrigationEvaluationHistory.AddAsync(evaluation, cancellationToken);
        try
        {
            await _context.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex))
        {
            _context.Entry(evaluation).State = EntityState.Detached;
            return false;
        }
    }

    public async Task<PageResult<IrrigationEvaluationHistory>> GetEvaluationsPageAsync(Guid deviceId, int pageNumber, int pageSize, CancellationToken cancellationToken = default)
    {
        pageNumber = Math.Max(1, pageNumber);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var query = _context.IrrigationEvaluationHistory.AsNoTracking().Where(item => item.DeviceId == deviceId);
        var total = await query.CountAsync(cancellationToken);
        var items = await query.OrderByDescending(item => item.EvaluatedAtUtc).ThenByDescending(item => item.Id)
            .Skip((pageNumber - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);
        return new PageResult<IrrigationEvaluationHistory>(items, total, pageNumber, pageSize);
    }

    public Task<int> DeleteEvaluationsBeforeAsync(DateTimeOffset cutoffUtc, CancellationToken cancellationToken = default) =>
        _context.IrrigationEvaluationHistory.Where(item => item.EvaluatedAtUtc < cutoffUtc)
            .ExecuteDeleteAsync(cancellationToken);

    private static bool IsUniqueViolation(DbUpdateException exception) =>
        exception.GetBaseException() is SqlException sqlException && sqlException.Number is 2601 or 2627;
}
