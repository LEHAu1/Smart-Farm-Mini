using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using SmartFarm.Application.Common.Configurations;
using SmartFarm.Infrastructure.Mqtt;
using SmartFarm.WebAPI.BackgroundServices;

namespace SmartFarm.UnitTests.Services;

public sealed class AlertEngineOptionsTests
{
    [Fact]
    public async Task WorkerDefaultsToDisabledAndDoesNotResolveEvaluationService()
    {
        var options = new AlertEngineOptions();
        Assert.False(options.Enabled);

        var scopes = new Mock<IServiceScopeFactory>(MockBehavior.Strict);
        var worker = new TelemetryAlertHostedService(
            scopes.Object,
            Options.Create(options),
            Options.Create(new MqttBrokerSettings()),
            new TelemetryWorkerRuntimeState(),
            NullLogger<TelemetryAlertHostedService>.Instance);

        await worker.StartAsync(CancellationToken.None);
        Assert.NotNull(worker.ExecuteTask);
        await worker.ExecuteTask;
        scopes.VerifyNoOtherCalls();
    }

    [Fact]
    public void EffectiveAlertIntervalsAreBounded()
    {
        var options = new AlertEngineOptions
        {
            EvaluationIntervalSeconds = 1,
            LowWaterDebounceSeconds = -1,
            StaleAfterSeconds = 1,
            DevicePageSize = 1000,
            MaxReadingsPerDevice = 0
        };

        Assert.Equal(5, options.SafeEvaluationIntervalSeconds);
        Assert.Equal(0, options.SafeLowWaterDebounceSeconds);
        Assert.Equal(30, options.SafeStaleAfterSeconds);
        Assert.Equal(250, options.SafeDevicePageSize);
        Assert.Equal(2, options.SafeMaxReadingsPerDevice);
    }
}
