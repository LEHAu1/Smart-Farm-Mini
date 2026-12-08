using Microsoft.Extensions.Options;
using Moq;
using SmartFarm.Application.Common.Configurations;
using SmartFarm.Application.Contracts.Persistence;
using SmartFarm.Application.Services;
using SmartFarm.Domain.Entities;
using SmartFarm.Domain.Enums;

namespace SmartFarm.UnitTests.Services;

public sealed class AlertEvaluationServiceTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 4, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task OfflineDevice_CreatesOneCriticalAlertUsingHeartbeatThreshold()
    {
        var device = CreateDevice();
        device.MarkOnline(Now.AddMinutes(-2));
        device.MarkOffline(Now.AddMinutes(-1));
        var alerts = new Mock<IAlertRepository>();
        var devices = CreateDeviceRepository(device);
        var readings = CreateReadingRepository();
        Alert? inserted = null;
        alerts.Setup(repo => repo.GetActiveByDeviceAndCodeAsync(device.Id, "DEVICE_OFFLINE", default))
            .ReturnsAsync((Alert?)null);
        alerts.Setup(repo => repo.GetLatestByDeviceAndCodeAsync(device.Id, "DEVICE_OFFLINE", default))
            .ReturnsAsync((Alert?)null);
        alerts.Setup(repo => repo.AddActiveIfMissingAsync(It.IsAny<Alert>(), default))
            .Callback<Alert, CancellationToken>((alert, _) => inserted = alert)
            .ReturnsAsync((Alert alert, CancellationToken _) => alert);

        await CreateEvaluator(alerts, devices, readings).EvaluatePageAsync(1, 10, 30);

        Assert.NotNull(inserted);
        Assert.Equal("DEVICE_OFFLINE", inserted.AlertCode);
        Assert.Equal(AlertSeverity.Critical, inserted.Severity);
    }

    [Fact]
    public async Task LowWater_RequiresContinuousBinaryZeroForDebounce()
    {
        var device = CreateDevice();
        device.MarkOnline(Now.AddMinutes(-1));
        var readingsRepo = CreateReadingRepository(
            Reading(device.Id, SensorType.AirTemperature, 22, Now.AddSeconds(-5)),
            Reading(device.Id, SensorType.AirHumidity, 50, Now.AddSeconds(-5)),
            Reading(device.Id, SensorType.WaterLevel, 0, Now.AddSeconds(-40)),
            Reading(device.Id, SensorType.WaterLevel, 0, Now.AddSeconds(-10)));
        Alert? inserted = null;
        var alerts = CreateAlertRepositoryForCreate(device, "LOW_WATER_LEVEL", alert => inserted = alert);

        await CreateEvaluator(alerts, CreateDeviceRepository(device), readingsRepo).EvaluatePageAsync(1, 10, 90);

        Assert.NotNull(inserted);
        Assert.Equal(AlertSeverity.Critical, inserted.Severity);
    }

    [Fact]
    public async Task LowWater_IntermediateValueNeverCreatesLowWaterAlert()
    {
        var device = CreateDevice();
        device.MarkOnline(Now.AddMinutes(-1));
        var alerts = new Mock<IAlertRepository>();
        var createdCodes = new List<string>();
        alerts.Setup(repo => repo.GetActiveByDeviceAndCodeAsync(device.Id, It.IsAny<string>(), default))
            .ReturnsAsync((Alert?)null);
        alerts.Setup(repo => repo.GetLatestByDeviceAndCodeAsync(device.Id, It.IsAny<string>(), default))
            .ReturnsAsync((Alert?)null);
        alerts.Setup(repo => repo.AddActiveIfMissingAsync(It.IsAny<Alert>(), default))
            .Callback<Alert, CancellationToken>((alert, _) => createdCodes.Add(alert.AlertCode))
            .ReturnsAsync((Alert alert, CancellationToken _) => alert);
        var readings = CreateReadingRepository(
            Reading(device.Id, SensorType.AirTemperature, 22, Now.AddSeconds(-5)),
            Reading(device.Id, SensorType.AirHumidity, 50, Now.AddSeconds(-5)),
            Reading(device.Id, SensorType.WaterLevel, 50, Now.AddSeconds(-5)));

        await CreateEvaluator(alerts, CreateDeviceRepository(device), readings).EvaluatePageAsync(1, 10, 90);

        Assert.DoesNotContain("LOW_WATER_LEVEL", createdCodes);
    }

    [Fact]
    public async Task LowWater_SingleZeroSampleDoesNotPassDebounce()
    {
        var device = CreateDevice();
        device.MarkOnline(Now.AddMinutes(-1));
        var createdCodes = new List<string>();
        var alerts = new Mock<IAlertRepository>();
        alerts.Setup(repo => repo.GetActiveByDeviceAndCodeAsync(device.Id, It.IsAny<string>(), default))
            .ReturnsAsync((Alert?)null);
        alerts.Setup(repo => repo.GetLatestByDeviceAndCodeAsync(device.Id, It.IsAny<string>(), default))
            .ReturnsAsync((Alert?)null);
        alerts.Setup(repo => repo.AddActiveIfMissingAsync(It.IsAny<Alert>(), default))
            .Callback<Alert, CancellationToken>((alert, _) => createdCodes.Add(alert.AlertCode))
            .ReturnsAsync((Alert alert, CancellationToken _) => alert);
        var readings = CreateReadingRepository(
            Reading(device.Id, SensorType.AirTemperature, 22, Now.AddSeconds(-5)),
            Reading(device.Id, SensorType.AirHumidity, 50, Now.AddSeconds(-5)),
            Reading(device.Id, SensorType.WaterLevel, 0, Now.AddSeconds(-40)));

        await CreateEvaluator(alerts, CreateDeviceRepository(device), readings).EvaluatePageAsync(1, 10, 90);

        Assert.DoesNotContain("LOW_WATER_LEVEL", createdCodes);
    }

    [Fact]
    public async Task OfflineDevice_DoesNotCreateStaleSensorAlerts()
    {
        var device = CreateDevice();
        device.MarkOnline(Now.AddMinutes(-5));
        device.MarkOffline(Now.AddMinutes(-1));
        var alerts = new Mock<IAlertRepository>();
        var observedCodes = new List<string>();
        alerts.Setup(repo => repo.GetActiveByDeviceAndCodeAsync(device.Id, It.IsAny<string>(), default))
            .ReturnsAsync((Guid _, string code, CancellationToken _) =>
            {
                observedCodes.Add(code);
                return null;
            });
        alerts.Setup(repo => repo.GetLatestByDeviceAndCodeAsync(device.Id, It.IsAny<string>(), default))
            .ReturnsAsync((Alert?)null);
        alerts.Setup(repo => repo.AddActiveIfMissingAsync(It.IsAny<Alert>(), default))
            .ReturnsAsync((Alert alert, CancellationToken _) => alert);

        await CreateEvaluator(alerts, CreateDeviceRepository(device), CreateReadingRepository())
            .EvaluatePageAsync(1, 10, 30);

        Assert.DoesNotContain(observedCodes, code => code.StartsWith("STALE_", StringComparison.Ordinal));
    }

    [Fact]
    public async Task OfflineAlert_IsMarkedConditionRecoveredWhenHeartbeatReturns()
    {
        var device = CreateDevice();
        device.MarkOnline(Now.AddSeconds(-5));
        var active = NewActiveAlert(device.Id, "DEVICE_OFFLINE");
        var alerts = CreateRecoveryRepository(device.Id, active);

        await CreateEvaluator(alerts, CreateDeviceRepository(device), CreateFreshReadings(device.Id))
            .EvaluatePageAsync(1, 10, 30);

        AssertConditionRecovered(active);
    }

    [Fact]
    public async Task StaleSensorAlert_IsMarkedConditionRecoveredWhenFreshReadingArrives()
    {
        var device = CreateDevice();
        device.MarkOnline(Now.AddSeconds(-5));
        var active = NewActiveAlert(device.Id, "STALE_AIR_TEMPERATURE");
        var alerts = CreateRecoveryRepository(device.Id, active);

        await CreateEvaluator(alerts, CreateDeviceRepository(device), CreateFreshReadings(device.Id))
            .EvaluatePageAsync(1, 10, 90);

        AssertConditionRecovered(active);
    }

    [Fact]
    public async Task LowWaterAlert_IsMarkedConditionRecoveredWhenBinaryFullStateArrives()
    {
        var device = CreateDevice();
        device.MarkOnline(Now.AddSeconds(-5));
        var active = NewActiveAlert(device.Id, "LOW_WATER_LEVEL");
        var alerts = CreateRecoveryRepository(device.Id, active);

        await CreateEvaluator(alerts, CreateDeviceRepository(device), CreateFreshReadings(device.Id, waterLevel: 100m))
            .EvaluatePageAsync(1, 10, 90);

        AssertConditionRecovered(active);
    }

    [Fact]
    public async Task StaleRulesCoverOnlySupportedExpectedSensors()
    {
        var device = CreateDevice();
        device.MarkOnline(Now.AddMinutes(-10));
        var alerts = new Mock<IAlertRepository>();
        var activeCodes = new List<string>();
        alerts.Setup(repo => repo.GetActiveByDeviceAndCodeAsync(device.Id, It.IsAny<string>(), default))
            .ReturnsAsync((Guid _, string code, CancellationToken _) =>
            {
                activeCodes.Add(code);
                return null;
            });
        alerts.Setup(repo => repo.GetLatestByDeviceAndCodeAsync(device.Id, It.IsAny<string>(), default))
            .ReturnsAsync((Alert?)null);

        await CreateEvaluator(alerts, CreateDeviceRepository(device), CreateReadingRepository())
            .EvaluatePageAsync(1, 10, 90);

        Assert.Contains("STALE_AIR_TEMPERATURE", activeCodes);
        Assert.Contains("STALE_AIR_HUMIDITY", activeCodes);
        Assert.Contains("STALE_WATER_LEVEL", activeCodes);
        Assert.DoesNotContain(activeCodes, code => code.Contains("SOIL", StringComparison.Ordinal));
        Assert.DoesNotContain(activeCodes, code => code.Contains("WATER_TEMPERATURE", StringComparison.Ordinal));
    }

    [Fact]
    public async Task ManualAcknowledgementSuppressesRepeatUntilRecoveryThenAllowsRetrigger()
    {
        var device = CreateDevice();
        device.MarkOnline(Now.AddMinutes(-1));
        var previous = new Alert(device.Id, "LOW_WATER_LEVEL", "Low water", "manual ack",
            AlertSeverity.Critical, Now.AddMinutes(-2));
        previous.Resolve(Now.AddMinutes(-1));

        var currentWater = 0m;
        var currentRecordedAt = Now.AddSeconds(-40);
        var readings = new Mock<ISensorReadingRepository>();
        readings.Setup(repo => repo.GetLatestByDeviceIdAsync(device.Id, It.IsAny<int>(), default))
            .ReturnsAsync(() =>
            {
                var latest = new List<SensorReading>
                {
                    Reading(device.Id, SensorType.AirTemperature, 22, Now.AddSeconds(-5)),
                    Reading(device.Id, SensorType.AirHumidity, 50, Now.AddSeconds(-5)),
                    Reading(device.Id, SensorType.WaterLevel, currentWater, currentRecordedAt)
                };
                if (currentWater == 0m)
                    latest.Add(Reading(device.Id, SensorType.WaterLevel, 0, currentRecordedAt.AddSeconds(-10)));
                return (IReadOnlyList<SensorReading>)latest;
            });

        var alerts = new Mock<IAlertRepository>();
        var inserted = new List<Alert>();
        alerts.Setup(repo => repo.GetActiveByDeviceAndCodeAsync(device.Id, It.IsAny<string>(), default))
            .ReturnsAsync((Alert?)null);
        alerts.Setup(repo => repo.GetLatestByDeviceAndCodeAsync(device.Id, "LOW_WATER_LEVEL", default))
            .ReturnsAsync(previous);
        alerts.Setup(repo => repo.GetLatestByDeviceAndCodeAsync(device.Id, It.Is<string>(code => code != "LOW_WATER_LEVEL"), default))
            .ReturnsAsync((Alert?)null);
        alerts.Setup(repo => repo.AddActiveIfMissingAsync(It.IsAny<Alert>(), default))
            .Callback<Alert, CancellationToken>((alert, _) => inserted.Add(alert))
            .ReturnsAsync((Alert alert, CancellationToken _) => alert);
        alerts.Setup(repo => repo.UpdateAsync(previous, default)).Returns(Task.CompletedTask);
        alerts.Setup(repo => repo.SaveChangesAsync(default)).ReturnsAsync(1);

        var clock = new MutableTimeProvider(Now);
        var evaluator = new AlertEvaluationService(
            alerts.Object,
            CreateDeviceRepository(device).Object,
            readings.Object,
            Options.Create(new AlertEngineOptions
            {
                Enabled = true,
                LowWaterDebounceSeconds = 30,
                StaleAfterSeconds = 300,
                DevicePageSize = 10,
                MaxReadingsPerDevice = 100
            }),
            clock);

        await evaluator.EvaluatePageAsync(1, 10, 90);
        Assert.Empty(inserted); // Still in low-water state; manual acknowledgement is respected.
        clock.Now = Now.AddSeconds(1);
        await evaluator.EvaluatePageAsync(1, 10, 90);
        Assert.Empty(inserted); // Repeated evaluation of the persistent condition stays suppressed.

        currentWater = 100m;
        currentRecordedAt = Now.AddSeconds(1);
        clock.Now = Now.AddSeconds(2);
        await evaluator.EvaluatePageAsync(1, 10, 90);
        Assert.Equal(AlertResolutionType.ManualAcknowledgement, previous.ResolutionType);
        Assert.Equal(clock.Now, previous.ConditionRecoveredAtUtc);

        currentWater = 0m;
        currentRecordedAt = Now.AddSeconds(-40); // stable low signal observed again
        clock.Now = Now.AddSeconds(3);
        await evaluator.EvaluatePageAsync(1, 10, 90);
        Assert.Single(inserted);
        Assert.Equal("LOW_WATER_LEVEL", inserted[0].AlertCode);
    }

    [Fact]
    public void ManualAcknowledgementAndConditionRecoveryRemainDistinctAndIdempotent()
    {
        var alert = new Alert(Guid.NewGuid(), "LOW_WATER_LEVEL", "Low water", "test",
            AlertSeverity.Critical, Now.AddMinutes(-1));
        alert.Resolve(Now);
        alert.MarkConditionRecovered(Now.AddSeconds(1));
        alert.MarkConditionRecovered(Now.AddSeconds(2));

        Assert.True(alert.IsResolved);
        Assert.Equal(AlertResolutionType.ManualAcknowledgement, alert.ResolutionType);
        Assert.Equal(Now, alert.ResolvedAtUtc);
        Assert.Equal(Now.AddSeconds(1), alert.ConditionRecoveredAtUtc);
    }

    private static AlertEvaluationService CreateEvaluator(
        Mock<IAlertRepository> alerts,
        Mock<IDeviceRepository> devices,
        Mock<ISensorReadingRepository> readings,
        AlertEngineOptions? options = null) => new(
            alerts.Object,
            devices.Object,
            readings.Object,
            Options.Create(options ?? new AlertEngineOptions
            {
                Enabled = true,
                LowWaterDebounceSeconds = 30,
                StaleAfterSeconds = 300,
                DevicePageSize = 10,
                MaxReadingsPerDevice = 100
            }),
            new FrozenTimeProvider(Now));

    private static Mock<IDeviceRepository> CreateDeviceRepository(Device device)
    {
        var repo = new Mock<IDeviceRepository>();
        repo.Setup(item => item.GetPagedAsync(null, null, null, true, 1, 10, default))
            .ReturnsAsync(((IReadOnlyList<Device>)new[] { device }, 1));
        return repo;
    }

    private static Mock<ISensorReadingRepository> CreateReadingRepository(params SensorReading[] readings)
    {
        var repo = new Mock<ISensorReadingRepository>();
        repo.Setup(item => item.GetLatestByDeviceIdAsync(It.IsAny<Guid>(), It.IsAny<int>(), default))
            .ReturnsAsync((Guid _, int _, CancellationToken _) => (IReadOnlyList<SensorReading>)readings);
        return repo;
    }

    private static Mock<IAlertRepository> CreateRecoveryRepository(Guid deviceId, Alert active)
    {
        var repo = new Mock<IAlertRepository>();
        repo.Setup(item => item.GetActiveByDeviceAndCodeAsync(deviceId, It.IsAny<string>(), default))
            .ReturnsAsync((Guid _, string code, CancellationToken _) =>
                code == active.AlertCode ? active : null);
        repo.Setup(item => item.GetLatestByDeviceAndCodeAsync(deviceId, It.IsAny<string>(), default))
            .ReturnsAsync((Alert?)null);
        repo.Setup(item => item.UpdateAsync(active, default)).Returns(Task.CompletedTask);
        repo.Setup(item => item.SaveChangesAsync(default)).ReturnsAsync(1);
        repo.Setup(item => item.AddActiveIfMissingAsync(It.IsAny<Alert>(), default))
            .ReturnsAsync((Alert alert, CancellationToken _) => alert);
        return repo;
    }

    private static Mock<ISensorReadingRepository> CreateFreshReadings(Guid deviceId, decimal waterLevel = 100m) =>
        CreateReadingRepository(
            Reading(deviceId, SensorType.AirTemperature, 22, Now.AddSeconds(-5)),
            Reading(deviceId, SensorType.AirHumidity, 50, Now.AddSeconds(-5)),
            Reading(deviceId, SensorType.WaterLevel, waterLevel, Now.AddSeconds(-5)));

    private static Alert NewActiveAlert(Guid deviceId, string code) =>
        new(deviceId, code, "Active alert", "active condition", AlertSeverity.Warning, Now.AddMinutes(-2));

    private static void AssertConditionRecovered(Alert alert)
    {
        Assert.True(alert.IsResolved);
        Assert.Equal(AlertResolutionType.ConditionRecovered, alert.ResolutionType);
        Assert.Equal(Now, alert.ResolvedAtUtc);
        Assert.Equal(Now, alert.ConditionRecoveredAtUtc);
    }

    private static Mock<IAlertRepository> CreateAlertRepositoryForCreate(
        Device device,
        string expectedCode,
        Action<Alert> onCreate)
    {
        var repo = new Mock<IAlertRepository>();
        repo.Setup(item => item.GetActiveByDeviceAndCodeAsync(device.Id, It.IsAny<string>(), default))
            .ReturnsAsync((Alert?)null);
        repo.Setup(item => item.GetLatestByDeviceAndCodeAsync(device.Id, It.IsAny<string>(), default))
            .ReturnsAsync((Alert?)null);
        repo.Setup(item => item.AddActiveIfMissingAsync(It.IsAny<Alert>(), default))
            .Callback<Alert, CancellationToken>((alert, _) =>
            {
                Assert.Equal(expectedCode, alert.AlertCode);
                onCreate(alert);
            })
            .ReturnsAsync((Alert alert, CancellationToken _) => alert);
        return repo;
    }

    private static Device CreateDevice()
    {
        var device = new Device(Guid.NewGuid(), "ALERT-TEST-001", "Alert test", Now.AddDays(-1));
        return device;
    }

    private static SensorReading Reading(Guid deviceId, SensorType type, decimal value, DateTimeOffset at) =>
        new(deviceId, type, value, type == SensorType.WaterLevel ? "%" : "unit", at, at.AddMilliseconds(1));

    private class FrozenTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private sealed class MutableTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = now;
        public override DateTimeOffset GetUtcNow() => Now;
    }
}
