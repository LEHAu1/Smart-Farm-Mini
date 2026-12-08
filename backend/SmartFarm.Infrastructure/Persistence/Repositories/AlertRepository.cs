using Microsoft.EntityFrameworkCore;
using Microsoft.Data.SqlClient;
using SmartFarm.Application.DTOs.Common;
using SmartFarm.Application.DTOs.Alert;
using SmartFarm.Domain.Enums;
using SmartFarm.Application.Contracts.Persistence;
using SmartFarm.Domain.Entities;
using SmartFarm.Infrastructure.Persistence.Data;

namespace SmartFarm.Infrastructure.Persistence.Repositories
{
    /// <summary>
    /// Hiện thực hóa Alert Repository sử dụng Entity Framework Core
    /// </summary>
    public class AlertRepository : IAlertRepository
    {
        private readonly SmartFarmDbContext _context;

        public AlertRepository(SmartFarmDbContext context)
        {
            _context = context ?? throw new ArgumentNullException(nameof(context));
        }

        public async Task<PageResult<Alert>> GetPagedAsync(Guid? ownerId, Guid? deviceId, string? alertCode, AlertSeverity? severity, bool? isResolved, PaginationParams pagination, CancellationToken cancellationToken = default)
        {
            var query = VisibleAlerts(ownerId);
            if (deviceId.HasValue)
                query = query.Where(item => item.DeviceId == deviceId.Value);
            if (!string.IsNullOrWhiteSpace(alertCode))
            {
                var normalizedCode = alertCode.Trim().ToUpperInvariant();
                query = query.Where(item => item.AlertCode == normalizedCode);
            }
            if (severity.HasValue)
                query = query.Where(item => item.Severity == severity.Value);
            if (isResolved.HasValue)
                query = query.Where(item => item.IsResolved == isResolved.Value);

            var total = await query.CountAsync(cancellationToken);
            var offset = ((long)pagination.PageIndex - 1) * pagination.PageSize;
            if (offset >= total)
                return new PageResult<Alert>(Array.Empty<Alert>(), total, pagination.PageIndex, pagination.PageSize);

            var items = await query.OrderByDescending(item => item.CreatedAtUtc)
                .ThenByDescending(item => item.Id)
                .Skip((int)offset)
                .Take(pagination.PageSize)
                .ToListAsync(cancellationToken);

            return new PageResult<Alert>(items, total, pagination.PageIndex, pagination.PageSize);
        }

        public async Task<AlertSummaryDto> GetSummaryAsync(Guid? ownerId, Guid? deviceId, string? alertCode, AlertSeverity? severity, bool? isResolved, CancellationToken cancellationToken = default)
        {
            var query = VisibleAlerts(ownerId);
            if (deviceId.HasValue)
                query = query.Where(alert => alert.DeviceId == deviceId.Value);
            if (!string.IsNullOrWhiteSpace(alertCode))
            {
                var normalizedCode = alertCode.Trim().ToUpperInvariant();
                query = query.Where(alert => alert.AlertCode == normalizedCode);
            }
            if (severity.HasValue)
                query = query.Where(alert => alert.Severity == severity.Value);
            if (isResolved.HasValue)
                query = query.Where(alert => alert.IsResolved == isResolved.Value);

            var summary = await query
                .GroupBy(_ => 1)
                .Select(group => new AlertSummaryDto(
                    group.Count(),
                    group.Count(alert => alert.Severity == AlertSeverity.Critical),
                    group.Count(alert => alert.Severity == AlertSeverity.Warning),
                    group.Count(alert => alert.Severity == AlertSeverity.Info),
                    group.Count(alert => !alert.IsResolved)))
                .SingleOrDefaultAsync(cancellationToken);

            return summary ?? new AlertSummaryDto(0, 0, 0, 0, 0);
        }

        private IQueryable<Alert> VisibleAlerts(Guid? ownerId)
        {
            var query = _context.Alerts.AsNoTracking();
            if (ownerId.HasValue)
                query = query.Where(item => _context.Devices.Any(device => device.Id == item.DeviceId && device.OwnerId == ownerId.Value));
            return query;
        }

        public async Task<Alert?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
        {
            return await _context.Alerts
                .FirstOrDefaultAsync(a => a.Id == id, cancellationToken);
        }

        public async Task<IReadOnlyList<Alert>> GetByDeviceIdAsync(
            Guid deviceId,
            bool? isResolved = null,
            int limit = 50,
            CancellationToken cancellationToken = default)
        {
            var query = _context.Alerts
                .AsNoTracking()
                .Where(a => a.DeviceId == deviceId);

            if (isResolved.HasValue)
            {
                query = query.Where(a => a.IsResolved == isResolved.Value);
            }

            return await query
                .OrderByDescending(a => a.CreatedAtUtc)
                .Take(limit)
                .ToListAsync(cancellationToken);
        }

        public async Task<IReadOnlyList<Alert>> GetUnresolvedAlertsAsync(CancellationToken cancellationToken = default)
        {
            return await _context.Alerts
                .AsNoTracking()
                .Where(a => !a.IsResolved)
                .OrderByDescending(a => a.CreatedAtUtc)
                .ToListAsync(cancellationToken);
        }

        public Task<Alert?> GetActiveByDeviceAndCodeAsync(
            Guid deviceId,
            string alertCode,
            CancellationToken cancellationToken = default)
        {
            var code = alertCode.Trim().ToUpperInvariant();
            return _context.Alerts.FirstOrDefaultAsync(alert =>
                alert.DeviceId == deviceId && alert.AlertCode == code && !alert.IsResolved,
                cancellationToken);
        }

        public Task<Alert?> GetLatestByDeviceAndCodeAsync(
            Guid deviceId,
            string alertCode,
            CancellationToken cancellationToken = default)
        {
            var code = alertCode.Trim().ToUpperInvariant();
            return _context.Alerts
                .OrderByDescending(alert => alert.CreatedAtUtc)
                .ThenByDescending(alert => alert.Id)
                .FirstOrDefaultAsync(alert => alert.DeviceId == deviceId && alert.AlertCode == code,
                    cancellationToken);
        }

        public async Task<Alert> AddActiveIfMissingAsync(
            Alert alert,
            CancellationToken cancellationToken = default)
        {
            await _context.Alerts.AddAsync(alert, cancellationToken);
            try
            {
                await _context.SaveChangesAsync(cancellationToken);
                return alert;
            }
            catch (DbUpdateException exception) when (IsActiveAlertUniqueViolation(exception))
            {
                _context.Entry(alert).State = EntityState.Detached;
                var winner = await GetActiveByDeviceAndCodeAsync(
                    alert.DeviceId, alert.AlertCode, cancellationToken);
                if (winner is null)
                    throw;

                return winner;
            }
        }

        private static bool IsActiveAlertUniqueViolation(DbUpdateException exception)
        {
            for (Exception? current = exception; current is not null; current = current.InnerException)
            {
                if (current is SqlException sqlException &&
                    (sqlException.Number == 2601 || sqlException.Number == 2627))
                    return true;
            }

            return false;
        }

        public async Task AddAsync(Alert alert, CancellationToken cancellationToken = default)
        {
            await _context.Alerts.AddAsync(alert, cancellationToken);
        }

        public Task UpdateAsync(Alert alert, CancellationToken cancellationToken = default)
        {
            _context.Alerts.Update(alert);
            return Task.CompletedTask;
        }

        public async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            return await _context.SaveChangesAsync(cancellationToken);
        }
    }
}
