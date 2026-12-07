using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using SmartFarm.Application.Common.Configurations;
using SmartFarm.Application.Contracts.Persistence;
using SmartFarm.Application.DTOs.Common;
using SmartFarm.Application.DTOs.Irrigation;
using SmartFarm.Application.Services;
using SmartFarm.Domain.Entities;
using SmartFarm.Domain.Enums;

namespace SmartFarm.UnitTests.Services;

public sealed class AutomaticIrrigationEvaluationServiceTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 7, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid OwnerId = Guid.Parse("E4D7AD2D-584A-4234-B4F0-113197C2A0A1");
    private static readonly Guid DeviceId = Guid.Parse("CE363C8D-650D-4AEC-920C-34A69D7CB23F");

    [Fact]
    public async Task EvaluationDisabledByDefault_DoesNotReadOrWriteRepository()
    {
        var repository = new Mock<IAutomaticIrrigationRepository>(MockBehavior.Strict);
        var service = CreateService(repository, new AutomaticIrrigationOptions());

        var count = await service.EvaluateBatchAsync();

        Assert.Equal(0, count);
        repository.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task NonDryRunConfiguration_FailsClosedWithoutEvaluatingOrWriting()
    {
        var repository = new Mock<IAutomaticIrrigationRepository>(MockBehavior.Strict);
        var options = new AutomaticIrrigationOptions { EvaluationEnabled = true, DryRun = false };
        var service = CreateService(repository, options);

        Assert.Equal(0, await service.EvaluateBatchAsync());
        repository.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task EnabledEvaluationPersistsDecisionAsDryRunAndBlocksUnverifiedSoilCalibration()
    {
        var repository = new Mock<IAutomaticIrrigationRepository>();
        IrrigationEvaluationHistory? stored = null;
        repository.Setup(x => x.GetEnabledRuleSnapshotsAsync(20, It.IsAny<CancellationToken>()))
            .ReturnsAsync([SafeSnapshot()]);
        repository.Setup(x => x.TryAddEvaluationAsync(It.IsAny<IrrigationEvaluationHistory>(), It.IsAny<CancellationToken>()))
            .Callback<IrrigationEvaluationHistory, CancellationToken>((value, _) => stored = value)
            .ReturnsAsync(true);
        var options = new AutomaticIrrigationOptions { EvaluationEnabled = true, DryRun = true };
        var service = CreateService(repository, options);

        var count = await service.EvaluateBatchAsync();

        Assert.Equal(1, count);
        Assert.NotNull(stored);
        Assert.Equal("Blocked", stored!.Decision);
        Assert.Contains("SOIL_CALIBRATION_NOT_VERIFIED", stored.ReasonCodesJson);
        Assert.True(stored.IsDryRun);
        Assert.False(stored.CommandCreated);
        Assert.Equal(31m, stored.SoilMoisture);
        Assert.Equal(100m, stored.WaterLevel);
        repository.Verify(x => x.TryAddEvaluationAsync(It.IsAny<IrrigationEvaluationHistory>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task HistoryPageMapsStablePaginationAndReasonCodes()
    {
        var repository = new Mock<IAutomaticIrrigationRepository>();
        var rule = CreateRule();
        var item = new IrrigationEvaluationHistory(rule.Id, DeviceId, Now, Now, "Blocked",
            ["WATER_LEVEL_LOW", "SOIL_CALIBRATION_NOT_VERIFIED"], 31m, Now.AddSeconds(-1), 0m, Now.AddSeconds(-1));
        repository.Setup(x => x.GetEvaluationsPageAsync(DeviceId, 2, 1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new PageResult<IrrigationEvaluationHistory>([item], 3, 2, 1));
        var service = CreateService(repository, new AutomaticIrrigationOptions());

        var result = await service.GetHistoryPageAsync(DeviceId, 2, 1);

        Assert.Equal(3, result.TotalCount);
        Assert.Equal(2, result.PageIndex);
        Assert.True(result.HasPreviousPage);
        Assert.True(result.HasNextPage);
        Assert.Equal(["WATER_LEVEL_LOW", "SOIL_CALIBRATION_NOT_VERIFIED"], result.Items.Single().ReasonCodes);
        Assert.True(result.Items.Single().IsDryRun);
        Assert.False(result.Items.Single().CommandCreated);
    }

    private static AutomaticIrrigationEvaluationService CreateService(
        Mock<IAutomaticIrrigationRepository> repository,
        AutomaticIrrigationOptions options) => new(
            repository.Object,
            new IrrigationSafetyEvaluator(),
            options,
            new FixedTimeProvider(Now),
            NullLogger<AutomaticIrrigationEvaluationService>.Instance);

    private static AutomaticIrrigationRuleSnapshot SafeSnapshot()
    {
        var device = new Device(OwnerId, "AUTO-TEST-001", "Test device", Now.AddHours(-1));
        device.MarkOnline(Now.AddSeconds(-20));
        var rule = new IrrigationRule(device.Id, "Test rule", 30m, 45m, 60, 45, Now.AddDays(-1));
        rule.Enable(Now.AddHours(-1));
        var soil = new SensorReading(device.Id, SensorType.SoilMoisture, 31m, "%", Now.AddSeconds(-10), Now.AddSeconds(-10));
        var water = new SensorReading(device.Id, SensorType.WaterLevel, 100m, "%", Now.AddSeconds(-10), Now.AddSeconds(-10));
        return new(rule, device, soil, water, null, null);
    }

    private static IrrigationRule CreateRule()
    {
        var rule = new IrrigationRule(DeviceId, "Test rule", 30m, 45m, 60, 45, Now.AddDays(-1));
        rule.Enable(Now.AddHours(-1));
        return rule;
    }

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
