using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Moq;
using SmartFarm.WebAPI.BackgroundServices;

namespace SmartFarm.UnitTests.Services;

public sealed class HourlySensorAggregationOptionsTests
{
    [Fact]
    public async Task WorkerDefaultsToDisabledAndDoesNotResolveRepository()
    {
        var options = new HourlySensorAggregationOptions();
        Assert.False(options.Enabled);

        var scopes = new Mock<IServiceScopeFactory>(MockBehavior.Strict);
        var worker = new HourlySensorAggregationHostedService(
            scopes.Object,
            Options.Create(options),
            new TelemetryWorkerRuntimeState(),
            NullLogger<HourlySensorAggregationHostedService>.Instance);

        await worker.StartAsync(CancellationToken.None);
        Assert.NotNull(worker.ExecuteTask);
        await worker.ExecuteTask;
        scopes.VerifyNoOtherCalls();
    }

    [Fact]
    public void EffectiveOptionsAreBounded()
    {
        var options = new HourlySensorAggregationOptions
        {
            BackfillDays = 1000,
            BatchHours = 1000,
            LateArrivalWindowHours = 100000,
            RecomputeIntervalMinutes = 0
        };

        Assert.Equal(90, options.EffectiveBackfillDays);
        Assert.Equal(24, options.EffectiveBatchHours);
        Assert.Equal(90 * 24, options.EffectiveLateArrivalWindowHours);
        Assert.Equal(TimeSpan.FromMinutes(1), options.EffectiveInterval);
    }
}
