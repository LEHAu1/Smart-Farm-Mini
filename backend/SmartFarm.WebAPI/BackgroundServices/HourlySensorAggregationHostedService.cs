using Microsoft.Extensions.Options;
using SmartFarm.Application.Contracts.Persistence;
using SmartFarm.Application.Services;

namespace SmartFarm.WebAPI.BackgroundServices;

/// <summary>
/// Opt-in, bounded hourly aggregate backfill and late-arrival refresh.
/// </summary>
public sealed class HourlySensorAggregationHostedService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly HourlySensorAggregationOptions _options;
    private readonly TelemetryWorkerRuntimeState _runtimeState;
    private readonly ILogger<HourlySensorAggregationHostedService> _logger;

    public HourlySensorAggregationHostedService(
        IServiceScopeFactory scopeFactory,
        IOptions<HourlySensorAggregationOptions> options,
        TelemetryWorkerRuntimeState runtimeState,
        ILogger<HourlySensorAggregationHostedService> logger)
    {
        _scopeFactory = scopeFactory;
        _options = options.Value;
        _runtimeState = runtimeState;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_options.Enabled)
        {
            _runtimeState.SetStatus(TelemetryWorkerRuntimeState.AggregationWorker, "Disabled");
            _logger.LogInformation("Hourly sensor aggregation worker is disabled.");
            return;
        }

        _runtimeState.SetStatus(TelemetryWorkerRuntimeState.AggregationWorker, "CheckingSchema");
        TelemetryWorkerSchemaCheck schemaCheck;
        try
        {
            await using var schemaScope = _scopeFactory.CreateAsyncScope();
            var schemaGuard = schemaScope.ServiceProvider.GetRequiredService<ITelemetryWorkerSchemaGuard>();
            schemaCheck = await schemaGuard.CheckAsync(TelemetryWorkerRuntimeState.AggregationWorker, stoppingToken);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            _runtimeState.SetStatus(TelemetryWorkerRuntimeState.AggregationWorker, "Stopped");
            return;
        }
        catch
        {
            _runtimeState.SetStatus(TelemetryWorkerRuntimeState.AggregationWorker, "SchemaCheckFailed");
            _logger.LogWarning("Hourly sensor aggregation remains inactive because schema compatibility could not be verified.");
            return;
        }

        if (!schemaCheck.IsCompatible)
        {
            _runtimeState.SetStatus(TelemetryWorkerRuntimeState.AggregationWorker, "BlockedBySchema");
            _logger.LogWarning(
                "Hourly sensor aggregation remains inactive; {MissingMigrationCount} required migration records and {MissingSchemaRequirementCount} schema requirements are missing.",
                schemaCheck.MissingMigrations.Count,
                schemaCheck.MissingSchemaRequirements.Count);
            return;
        }

        _runtimeState.SetStatus(TelemetryWorkerRuntimeState.AggregationWorker, "Enabled");

        var now = HourlySensorAggregationMath.FloorToUtcHour(DateTimeOffset.UtcNow);
        var cursor = now.AddDays(-_options.EffectiveBackfillDays);
        try
        {
            await RecomputeBatchesAsync(cursor, now, stoppingToken);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            _runtimeState.SetStatus(TelemetryWorkerRuntimeState.AggregationWorker, "Stopped");
            return;
        }
        catch (Exception)
        {
            _runtimeState.SetStatus(TelemetryWorkerRuntimeState.AggregationWorker, "RuntimeError");
            _logger.LogError("Hourly sensor aggregation startup backfill failed; exception details are omitted.");
            return;
        }

        using var timer = new PeriodicTimer(_options.EffectiveInterval);
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                if (!await timer.WaitForNextTickAsync(stoppingToken))
                    break;
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }

            now = HourlySensorAggregationMath.FloorToUtcHour(DateTimeOffset.UtcNow);
            var from = now.AddHours(-_options.EffectiveLateArrivalWindowHours);
            try
            {
                await RecomputeBatchesAsync(from, now, stoppingToken);
                _runtimeState.SetStatus(TelemetryWorkerRuntimeState.AggregationWorker, "Enabled");
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                _runtimeState.SetStatus(TelemetryWorkerRuntimeState.AggregationWorker, "Stopped");
                break;
            }
            catch (Exception)
            {
                _runtimeState.SetStatus(TelemetryWorkerRuntimeState.AggregationWorker, "RuntimeError");
                _logger.LogError("Hourly sensor aggregation refresh failed; exception details are omitted.");
            }
        }
    }

    private async Task RecomputeBatchesAsync(
        DateTimeOffset fromUtcInclusive,
        DateTimeOffset toUtcExclusive,
        CancellationToken cancellationToken)
    {
        var batchSize = TimeSpan.FromHours(_options.EffectiveBatchHours);
        for (var cursor = fromUtcInclusive; cursor < toUtcExclusive;)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var next = cursor + batchSize;
            if (next > toUtcExclusive)
                next = toUtcExclusive;

            await using var scope = _scopeFactory.CreateAsyncScope();
            var repository = scope.ServiceProvider.GetRequiredService<ISensorReadingAggregateRepository>();
            var affected = await repository.RecomputeHourlyAggregatesAsync(cursor, next, cancellationToken);
            _logger.LogDebug(
                "Recomputed hourly sensor aggregates for {FromUtc} through {ToUtc}; affected rows: {Rows}.",
                cursor, next, affected);
            cursor = next;
        }
    }
}
