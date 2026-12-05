using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using SmartFarm.Application.Common.Configurations;
using SmartFarm.Application.Contracts.Persistence;
using SmartFarm.Application.Contracts.Services;
using SmartFarm.Infrastructure.Mqtt;
using SmartFarm.WebAPI.BackgroundServices;

namespace SmartFarm.UnitTests.Services;

public sealed class TelemetryWorkerHostedServiceTests
{
    [Fact]
    public async Task EnabledAggregationWorkerRunsBoundedBackfillThenStopsCleanly()
    {
        var firstBatch = new TaskCompletionSource<(DateTimeOffset From, DateTimeOffset To)>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var repository = new Mock<ISensorReadingAggregateRepository>();
        var schemaGuard = new Mock<ITelemetryWorkerSchemaGuard>();
        schemaGuard.Setup(x => x.CheckAsync(TelemetryWorkerRuntimeState.AggregationWorker, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new TelemetryWorkerSchemaCheck(true, Array.Empty<string>(), Array.Empty<string>()));
        repository.Setup(x => x.RecomputeHourlyAggregatesAsync(
                It.IsAny<DateTimeOffset>(), It.IsAny<DateTimeOffset>(), It.IsAny<CancellationToken>()))
            .Callback<DateTimeOffset, DateTimeOffset, CancellationToken>((from, to, _) =>
                firstBatch.TrySetResult((from, to)))
            .ReturnsAsync(0);

        var services = new ServiceCollection();
        services.AddScoped(_ => repository.Object);
        services.AddScoped(_ => schemaGuard.Object);
        await using var provider = services.BuildServiceProvider();
        var runtimeState = new TelemetryWorkerRuntimeState();
        var worker = new HourlySensorAggregationHostedService(
            provider.GetRequiredService<IServiceScopeFactory>(),
            Options.Create(new HourlySensorAggregationOptions
            {
                Enabled = true,
                BackfillDays = 1,
                BatchHours = 24,
                RecomputeIntervalMinutes = 60
            }),
            runtimeState,
            NullLogger<HourlySensorAggregationHostedService>.Instance);

        await worker.StartAsync(CancellationToken.None);
        var range = await firstBatch.Task.WaitAsync(TimeSpan.FromSeconds(5));
        await worker.StopAsync(CancellationToken.None);

        Assert.Equal(TimeSpan.FromHours(24), range.To - range.From);
        Assert.Equal(TimeSpan.Zero, range.From.Offset);
        Assert.Equal(0, range.From.Minute);
        Assert.Equal(0, range.From.Second);
        Assert.Equal("Enabled", runtimeState.AggregationStatus);
        schemaGuard.Verify(x => x.CheckAsync(TelemetryWorkerRuntimeState.AggregationWorker,
            It.IsAny<CancellationToken>()), Times.Once);
        repository.Verify(x => x.RecomputeHourlyAggregatesAsync(
            range.From, range.To, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task EnabledAlertWorkerRunsOneBoundedPageWithoutMqttPublisher()
    {
        var firstScan = new TaskCompletionSource<(int Page, int Size, int OfflineAfter)>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var evaluator = new Mock<IAlertEvaluationService>();
        var schemaGuard = new Mock<ITelemetryWorkerSchemaGuard>();
        schemaGuard.Setup(x => x.CheckAsync(TelemetryWorkerRuntimeState.AlertWorker, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new TelemetryWorkerSchemaCheck(true, Array.Empty<string>(), Array.Empty<string>()));
        evaluator.Setup(x => x.EvaluatePageAsync(
                It.IsAny<int>(), It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .Callback<int, int, int, CancellationToken>((page, size, offlineAfter, _) =>
                firstScan.TrySetResult((page, size, offlineAfter)))
            .ReturnsAsync(1);

        var services = new ServiceCollection();
        services.AddScoped(_ => evaluator.Object);
        services.AddScoped(_ => schemaGuard.Object);
        await using var provider = services.BuildServiceProvider();
        var runtimeState = new TelemetryWorkerRuntimeState();
        var worker = new TelemetryAlertHostedService(
            provider.GetRequiredService<IServiceScopeFactory>(),
            Options.Create(new AlertEngineOptions
            {
                Enabled = true,
                EvaluationIntervalSeconds = 3600,
                DevicePageSize = 7
            }),
            Options.Create(new MqttBrokerSettings { DeviceOfflineAfterSeconds = 91 }),
            runtimeState,
            NullLogger<TelemetryAlertHostedService>.Instance);

        await worker.StartAsync(CancellationToken.None);
        var scan = await firstScan.Task.WaitAsync(TimeSpan.FromSeconds(5));
        await worker.StopAsync(CancellationToken.None);

        Assert.Equal((1, 7, 91), scan);
        Assert.Equal("Enabled", runtimeState.AlertStatus);
        schemaGuard.Verify(x => x.CheckAsync(TelemetryWorkerRuntimeState.AlertWorker,
            It.IsAny<CancellationToken>()), Times.Once);
        evaluator.Verify(x => x.EvaluatePageAsync(1, 7, 91, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task EnabledAggregationWorkerDoesNotResolveRepositoryBeforeSchemaPasses()
    {
        var repository = new Mock<ISensorReadingAggregateRepository>(MockBehavior.Strict);
        var schemaGuard = new Mock<ITelemetryWorkerSchemaGuard>();
        schemaGuard.Setup(x => x.CheckAsync(TelemetryWorkerRuntimeState.AggregationWorker, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new TelemetryWorkerSchemaCheck(false,
                new[] { "20261125012849_AddDeviceCommandDispatchLeases" }, Array.Empty<string>()));

        var services = new ServiceCollection();
        services.AddScoped(_ => repository.Object);
        services.AddScoped(_ => schemaGuard.Object);
        await using var provider = services.BuildServiceProvider();
        var runtimeState = new TelemetryWorkerRuntimeState();
        var worker = new HourlySensorAggregationHostedService(
            provider.GetRequiredService<IServiceScopeFactory>(),
            Options.Create(new HourlySensorAggregationOptions { Enabled = true, BackfillDays = 1 }),
            runtimeState,
            NullLogger<HourlySensorAggregationHostedService>.Instance);

        await worker.StartAsync(CancellationToken.None);
        Assert.NotNull(worker.ExecuteTask);
        await worker.ExecuteTask!;

        Assert.Equal("BlockedBySchema", runtimeState.AggregationStatus);
        repository.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task EnabledAlertWorkerDoesNotResolveEvaluatorWhenMigrationEightIsMissing()
    {
        var evaluator = new Mock<IAlertEvaluationService>(MockBehavior.Strict);
        var schemaGuard = new Mock<ITelemetryWorkerSchemaGuard>();
        schemaGuard.Setup(x => x.CheckAsync(TelemetryWorkerRuntimeState.AlertWorker, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new TelemetryWorkerSchemaCheck(false,
                new[] { "20261204120000_AddTelemetryAlertResolutionAndActiveIndex" }, Array.Empty<string>()));

        var services = new ServiceCollection();
        services.AddScoped(_ => evaluator.Object);
        services.AddScoped(_ => schemaGuard.Object);
        await using var provider = services.BuildServiceProvider();
        var runtimeState = new TelemetryWorkerRuntimeState();
        var worker = new TelemetryAlertHostedService(
            provider.GetRequiredService<IServiceScopeFactory>(),
            Options.Create(new AlertEngineOptions { Enabled = true }),
            Options.Create(new MqttBrokerSettings()),
            runtimeState,
            NullLogger<TelemetryAlertHostedService>.Instance);

        await worker.StartAsync(CancellationToken.None);
        Assert.NotNull(worker.ExecuteTask);
        await worker.ExecuteTask!;

        Assert.Equal("BlockedBySchema", runtimeState.AlertStatus);
        evaluator.VerifyNoOtherCalls();
    }
}
