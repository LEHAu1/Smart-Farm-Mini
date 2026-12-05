using SmartFarm.Application.Common.Configurations;
using SmartFarm.Application.Contracts.Persistence;
using SmartFarm.Application.Contracts.Services;
using SmartFarm.Domain.Entities;
using SmartFarm.Domain.Enums;

namespace SmartFarm.Application.Services;

/// <summary>Evaluates telemetry-derived alert conditions; it never controls devices.</summary>
public sealed class AlertEvaluationService : IAlertEvaluationService
{
    private const string DeviceOfflineCode = "DEVICE_OFFLINE";
    private const string LowWaterCode = "LOW_WATER_LEVEL";
    private static readonly (SensorType Type, string Code, string Label)[] ExpectedSensors =
    [
        (SensorType.AirTemperature, "STALE_AIR_TEMPERATURE", "Nhiệt độ không khí"),
        (SensorType.AirHumidity, "STALE_AIR_HUMIDITY", "Độ ẩm không khí"),
        (SensorType.WaterLevel, "STALE_WATER_LEVEL", "Mực nước")
    ];

    private readonly IAlertRepository _alerts;
    private readonly IDeviceRepository _devices;
    private readonly ISensorReadingRepository _readings;
    private readonly AlertEngineOptions _options;
    private readonly TimeProvider _clock;

    public AlertEvaluationService(
        IAlertRepository alerts,
        IDeviceRepository devices,
        ISensorReadingRepository readings,
        Microsoft.Extensions.Options.IOptions<AlertEngineOptions> options,
        TimeProvider clock)
    {
        _alerts = alerts;
        _devices = devices;
        _readings = readings;
        _options = options.Value;
        _clock = clock;
    }

    public async Task<int> EvaluatePageAsync(
        int pageNumber,
        int pageSize,
        int deviceOfflineAfterSeconds,
        CancellationToken cancellationToken = default)
    {
        var now = _clock.GetUtcNow();
        var safePageNumber = Math.Max(1, pageNumber);
        var safePageSize = Math.Clamp(pageSize, 1, _options.SafeDevicePageSize);
        var (devices, totalCount) = await _devices.GetPagedAsync(
            ownerId: null,
            keyword: null,
            isOnline: null,
            isActive: true,
            pageNumber: safePageNumber,
            pageSize: safePageSize,
            cancellationToken);

        foreach (var device in devices)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (device.IsDeleted)
                continue;

            var latestReadings = await _readings.GetLatestByDeviceIdAsync(
                device.Id, _options.SafeMaxReadingsPerDevice, cancellationToken);

            await EvaluateOfflineAsync(device, now, deviceOfflineAfterSeconds, cancellationToken);
            await EvaluateStaleSensorsAsync(device, latestReadings, now, cancellationToken);
            await EvaluateLowWaterAsync(device, latestReadings, now, cancellationToken);
        }

        return totalCount;
    }

    private Task EvaluateOfflineAsync(
        Device device,
        DateTimeOffset now,
        int offlineAfterSeconds,
        CancellationToken cancellationToken)
    {
        var threshold = Math.Clamp(offlineAfterSeconds, 1, 86400);
        bool condition;
        if (device.IsOnline)
            condition = false;
        else
            condition = device.LastSeenAtUtc.HasValue &&
                        now - device.LastSeenAtUtc.Value >= TimeSpan.FromSeconds(threshold);

        return EvaluateConditionAsync(
            device, DeviceOfflineCode,
            "Thiết bị ngoại tuyến",
            $"Thiết bị không gửi heartbeat trong ít nhất {threshold} giây.",
            AlertSeverity.Critical,
            condition,
            now,
            cancellationToken);
    }

    private async Task EvaluateStaleSensorsAsync(
        Device device,
        IReadOnlyList<SensorReading> readings,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        // Device-offline is a separate condition. Do not create or resolve sensor-stale
        // alerts while the heartbeat state says that the device is offline.
        if (!device.IsOnline)
            return;

        var staleAfter = TimeSpan.FromSeconds(_options.SafeStaleAfterSeconds);
        foreach (var expected in ExpectedSensors)
        {
            var latest = readings
                .Where(reading => reading.SensorType == expected.Type)
                .OrderByDescending(reading => reading.RecordedAtUtc)
                .ThenByDescending(reading => reading.Id)
                .FirstOrDefault();

            var stale = latest is null
                ? now - device.CreatedAtUtc >= staleAfter
                : now - latest.RecordedAtUtc >= staleAfter;

            await EvaluateConditionAsync(
                device,
                expected.Code,
                $"Dữ liệu {expected.Label} đã cũ",
                latest is null
                    ? $"Chưa nhận dữ liệu {expected.Label} sau thời gian chờ {staleAfter.TotalSeconds:0} giây."
                    : $"Không nhận dữ liệu {expected.Label} mới trong {staleAfter.TotalSeconds:0} giây.",
                AlertSeverity.Warning,
                stale,
                now,
                cancellationToken);
        }
    }

    private async Task EvaluateLowWaterAsync(
        Device device,
        IReadOnlyList<SensorReading> readings,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        if (!device.IsOnline)
            return;

        var water = readings
            .Where(reading => reading.SensorType == SensorType.WaterLevel)
            .OrderByDescending(reading => reading.RecordedAtUtc)
            .ThenByDescending(reading => reading.Id)
            .ToList();

        if (water.Count == 0 || now - water[0].RecordedAtUtc >= TimeSpan.FromSeconds(_options.SafeStaleAfterSeconds))
            return; // Unknown/stale telemetry is not a low-water signal.

        if (water[0].Value == 100m)
        {
            await EvaluateConditionAsync(device, LowWaterCode, "Mực nước thấp",
                "Mực nước đã xuống dưới ngưỡng an toàn.", AlertSeverity.Critical,
                conditionActive: false, now, cancellationToken);
            return;
        }

        if (water[0].Value != 0m)
            return; // Contract is binary. Never infer a level from intermediate values.

        var earliestContinuousZero = water[0].RecordedAtUtc;
        var continuousZeroSamples = 1;
        for (var index = 1; index < water.Count; index++)
        {
            if (water[index].Value != 0m)
                break;
            earliestContinuousZero = water[index].RecordedAtUtc;
            continuousZeroSamples++;
        }

        var debounce = TimeSpan.FromSeconds(_options.SafeLowWaterDebounceSeconds);
        if (continuousZeroSamples < 2 || now - earliestContinuousZero < debounce)
            return; // Condition is not yet stable; preserve any existing alert state.

        await EvaluateConditionAsync(device, LowWaterCode, "Mực nước thấp",
            "Phao báo thiếu nước liên tục qua thời gian debounce.", AlertSeverity.Critical,
            conditionActive: true, now, cancellationToken);
    }

    private async Task EvaluateConditionAsync(
        Device device,
        string code,
        string title,
        string message,
        AlertSeverity severity,
        bool conditionActive,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var active = await _alerts.GetActiveByDeviceAndCodeAsync(device.Id, code, cancellationToken);
        if (conditionActive)
        {
            if (active is not null)
                return;

            var latest = await _alerts.GetLatestByDeviceAndCodeAsync(device.Id, code, cancellationToken);
            if (latest is { ResolutionType: AlertResolutionType.ManualAcknowledgement, ConditionRecoveredAtUtc: null })
                return; // Manual acknowledgement is respected until an observed recovery.

            var alert = new Alert(device.Id, code, title, message, severity, now);
            await _alerts.AddActiveIfMissingAsync(alert, cancellationToken);
            return;
        }

        if (active is not null)
        {
            active.MarkConditionRecovered(now);
            await _alerts.UpdateAsync(active, cancellationToken);
            await _alerts.SaveChangesAsync(cancellationToken);
            return;
        }

        var previous = await _alerts.GetLatestByDeviceAndCodeAsync(device.Id, code, cancellationToken);
        if (previous is { ResolutionType: AlertResolutionType.ManualAcknowledgement, ConditionRecoveredAtUtc: null })
        {
            previous.MarkConditionRecovered(now);
            await _alerts.UpdateAsync(previous, cancellationToken);
            await _alerts.SaveChangesAsync(cancellationToken);
        }
    }
}
