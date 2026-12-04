using Microsoft.Extensions.Logging;
using SmartFarm.Application.Contracts.Persistence;
using SmartFarm.Application.Contracts.Services;
using SmartFarm.Application.DTOs.Alert;
using SmartFarm.Application.DTOs.Common;
using SmartFarm.Domain.Enums;
using SmartFarm.Domain.Entities;
using SmartFarm.Domain.Exceptions;

namespace SmartFarm.Application.Services
{
    /// <summary>
    /// Hiện thực hóa Alert Service xử lý nghiệp vụ cảnh báo sự cố
    /// </summary>
    public class AlertService : IAlertService
    {
        private readonly IAlertRepository _alertRepository;
        private readonly IDeviceRepository _deviceRepository;
        private readonly ILogger<AlertService> _logger;
        private readonly TimeProvider _clock;

        public AlertService(
            IAlertRepository alertRepository,
            IDeviceRepository deviceRepository,
            ILogger<AlertService> logger,
            TimeProvider? clock = null)
        {
            _alertRepository = alertRepository ?? throw new ArgumentNullException(nameof(alertRepository));
            _deviceRepository = deviceRepository ?? throw new ArgumentNullException(nameof(deviceRepository));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
            _clock = clock ?? TimeProvider.System;
        }

        public async Task<AlertDto> CreateAlertAsync(
            CreateAlertRequest request,
            CancellationToken cancellationToken = default)
        {
            if (request == null)
                throw new ArgumentNullException(nameof(request));

            var device = await _deviceRepository.GetByIdAsync(request.DeviceId, cancellationToken);
            if (device == null)
            {
                _logger.LogWarning("Không thể tạo cảnh báo: Thiết bị ID {DeviceId} không tồn tại.", request.DeviceId);
                throw new DeviceNotFoundException(request.DeviceId);
            }

            var alert = new Alert(
                request.DeviceId,
                request.AlertCode,
                request.Title,
                request.Message,
                request.Severity,
                _clock.GetUtcNow());

            alert = await _alertRepository.AddActiveIfMissingAsync(alert, cancellationToken);

            _logger.LogWarning("Phát sinh cảnh báo mới [{Severity}] {AlertCode} trên thiết bị {DeviceId}: {Title}",
                alert.Severity, alert.AlertCode, alert.DeviceId, alert.Title);

            return MapToDto(alert);
        }

        public async Task<AlertDto?> GetByIdAsync(Guid alertId, CancellationToken cancellationToken = default)
        {
            var alert = await _alertRepository.GetByIdAsync(alertId, cancellationToken);
            return alert != null ? MapToDto(alert) : null;
        }

        public async Task<IReadOnlyList<AlertDto>> GetByDeviceIdAsync(
            Guid deviceId,
            bool? isResolved = null,
            int limit = 50,
            CancellationToken cancellationToken = default)
        {
            var alerts = await _alertRepository.GetByDeviceIdAsync(deviceId, isResolved, limit, cancellationToken);
            return alerts.Select(MapToDto).ToList();
        }

        public async Task<IReadOnlyList<AlertDto>> GetUnresolvedAlertsAsync(CancellationToken cancellationToken = default)
        {
            var alerts = await _alertRepository.GetUnresolvedAlertsAsync(cancellationToken);
            return alerts.Select(MapToDto).ToList();
        }

        public async Task<AlertDto> ResolveAlertAsync(Guid alertId, CancellationToken cancellationToken = default)
        {
            var alert = await _alertRepository.GetByIdAsync(alertId, cancellationToken);
            if (alert == null)
            {
                throw new KeyNotFoundException($"Alert with ID '{alertId}' was not found.");
            }

            alert.Resolve(_clock.GetUtcNow());

            await _alertRepository.UpdateAsync(alert, cancellationToken);
            await _alertRepository.SaveChangesAsync(cancellationToken);

            _logger.LogInformation("Cảnh báo ID {AlertId} đã được đánh dấu xử lý thành công.", alertId);
            return MapToDto(alert);
        }

        public async Task<PageResult<AlertDto>> GetPagedAsync(Guid? ownerId, Guid? deviceId, string? alertCode, AlertSeverity? severity, bool? isResolved, PaginationParams pagination, CancellationToken cancellationToken = default)
        {
            var page = await _alertRepository.GetPagedAsync(ownerId, deviceId, alertCode, severity, isResolved, pagination, cancellationToken);
            return new PageResult<AlertDto>(page.Items.Select(MapToDto).ToList(), page.TotalCount, page.PageIndex, page.PageSize);
        }

        public Task<AlertSummaryDto> GetSummaryAsync(Guid? ownerId, Guid? deviceId, string? alertCode, AlertSeverity? severity, bool? isResolved, CancellationToken cancellationToken = default)
        {
            return _alertRepository.GetSummaryAsync(ownerId, deviceId, alertCode, severity, isResolved, cancellationToken);
        }

        private static AlertDto MapToDto(Alert entity)
        {
            return new AlertDto
            {
                Id = entity.Id,
                DeviceId = entity.DeviceId,
                AlertCode = entity.AlertCode,
                Title = entity.Title,
                Message = entity.Message,
                Severity = entity.Severity,
                IsResolved = entity.IsResolved,
                CreatedAtUtc = entity.CreatedAtUtc,
                ResolvedAtUtc = entity.ResolvedAtUtc,
                ResolutionType = entity.ResolutionType?.ToString(),
                ConditionRecoveredAtUtc = entity.ConditionRecoveredAtUtc
            };
        }
    }
}
